using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/products/{productId}/variants")]
[Authorize(Roles = "Administrador,Vendedor")]
public class VariantesProductoController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<VariantesProductoController> _logger;

    public VariantesProductoController(AppDbContext context, ILogger<VariantesProductoController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: api/products/{productId}/variants
    [HttpGet]
    public async Task<ActionResult<List<VarianteProductoDto>>> GetVariantes(int productId)
    {
        var producto = await _context.Productos.FindAsync(productId);
        if (producto == null)
            return NotFound(new { message = "Producto no encontrado" });

        var variantes = await _context.VariantesProducto
            .Where(v => v.ProductoId == productId)
            .OrderBy(v => v.Talla)
            .Select(v => new VarianteProductoDto
            {
                Id = v.Id,
                ProductoId = v.ProductoId,
                NombreProducto = producto.Nombre,
                Marca = producto.Marca,
                Talla = v.Talla,
                Stock = v.Stock,
                Activo = v.Activo
            })
            .ToListAsync();

        return Ok(variantes);
    }

    // GET: api/products/{productId}/variants/{id}
    [HttpGet("{id}")]
    public async Task<ActionResult<VarianteProductoDto>> GetVariante(int productId, int id)
    {
        var variante = await _context.VariantesProducto
            .Include(v => v.Producto)
            .FirstOrDefaultAsync(v => v.Id == id && v.ProductoId == productId);

        if (variante == null)
            return NotFound(new { message = "Variante no encontrada" });

        return Ok(new VarianteProductoDto
        {
            Id = variante.Id,
            ProductoId = variante.ProductoId,
            NombreProducto = variante.Producto.Nombre,
            Marca = variante.Producto.Marca,
            Talla = variante.Talla,
            Stock = variante.Stock,
            Activo = variante.Activo
        });
    }

    // POST: api/products/{productId}/variants
    [HttpPost]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<VarianteProductoDto>> CrearVariante(int productId, [FromBody] CrearVarianteProductoDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var producto = await _context.Productos.Include(p => p.Variantes)
            .FirstOrDefaultAsync(p => p.Id == productId);
        if (producto == null)
            return NotFound(new { message = "Producto no encontrado" });

        if (await HayReservaSinVariante(productId))
            return Conflict(new { message = "Resuelve las reservas sin talla antes de cambiar el modelo de stock." });

        var existe = await _context.VariantesProducto
            .AnyAsync(v => v.ProductoId == productId && v.Talla == dto.Talla.Trim());
        if (existe)
            return Conflict(new { message = $"Ya existe una variante con talla '{dto.Talla}' para este producto" });

        var variante = new VarianteProducto
        {
            ProductoId = productId,
            Talla = dto.Talla.Trim(),
            Stock = dto.Stock,
            Activo = true,
            FechaCreacion = DateTimeHelper.GetPeruDateTime()
        };

        if (!StockInicialDistribuido(producto, [variante]))
            return Conflict(new { message = "Distribuye el stock existente entre las tallas antes de guardar" });
        var total = producto.CalcularStockDeVariantesActivas() + variante.Stock;
        if (total > int.MaxValue)
            return BadRequest(new { message = "El stock total supera el límite permitido" });

        producto.Stock = (int)total;
        producto.FechaActualizacion = variante.FechaCreacion;
        _context.VariantesProducto.Add(variante);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Variante creada: Producto {ProductoId} Talla {Talla} Stock {Stock}",
            productId, variante.Talla, variante.Stock);

        var result = new VarianteProductoDto
        {
            Id = variante.Id,
            ProductoId = variante.ProductoId,
            NombreProducto = producto.Nombre,
            Marca = producto.Marca,
            Talla = variante.Talla,
            Stock = variante.Stock,
            Activo = variante.Activo
        };

        return CreatedAtAction(nameof(GetVariante), new { productId, id = variante.Id }, result);
    }

    // POST: api/products/{productId}/variants/bulk
    [HttpPost("bulk")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> CrearVariantesMasivo(int productId, [FromBody] List<CrearVarianteProductoDto> dtos)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var producto = await _context.Productos.Include(p => p.Variantes)
            .FirstOrDefaultAsync(p => p.Id == productId);
        if (producto == null)
            return NotFound(new { message = "Producto no encontrado" });

        if (dtos == null || !dtos.Any())
            return BadRequest(new { message = "Debe enviar al menos una variante" });

        var tallas = dtos.Select(d => d.Talla.Trim()).ToList();
        if (tallas.Distinct().Count() != tallas.Count)
            return BadRequest(new { message = "El request contiene tallas duplicadas" });

        var tallasExistentes = await _context.VariantesProducto
            .Where(v => v.ProductoId == productId && tallas.Contains(v.Talla))
            .Select(v => v.Talla)
            .ToListAsync();

        var nuevasVariantes = dtos
            .Where(d => !tallasExistentes.Contains(d.Talla.Trim()))
            .Select(d => new VarianteProducto
            {
                ProductoId = productId,
                Talla = d.Talla.Trim(),
                Stock = d.Stock,
                Activo = true,
                FechaCreacion = DateTimeHelper.GetPeruDateTime()
            }).ToList();

        if (nuevasVariantes.Count > 0)
        {
            if (await HayReservaSinVariante(productId))
                return Conflict(new { message = "Resuelve las reservas sin talla antes de cambiar el modelo de stock." });

            if (!StockInicialDistribuido(producto, nuevasVariantes))
                return Conflict(new { message = "Distribuye el stock existente entre las tallas antes de guardar" });
            var total = producto.CalcularStockDeVariantesActivas() + nuevasVariantes.Sum(v => (long)v.Stock);
            if (total > int.MaxValue)
                return BadRequest(new { message = "El stock total supera el límite permitido" });

            producto.Stock = (int)total;
            producto.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
            _context.VariantesProducto.AddRange(nuevasVariantes);
            await _context.SaveChangesAsync();
        }

        return Ok(new
        {
            created = nuevasVariantes.Count,
            skipped = tallasExistentes,
            message = $"{nuevasVariantes.Count} variante(s) creadas, {tallasExistentes.Count} ya existían"
        });
    }

    // PUT: api/products/{productId}/variants/{id}/stock
    [HttpPut("{id}/stock")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> ActualizarStock(int productId, int id, [FromBody] ActualizarStockVarianteDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var producto = await _context.Productos.Include(p => p.Variantes)
            .FirstOrDefaultAsync(p => p.Id == productId);
        var variante = producto?.Variantes.FirstOrDefault(v => v.Id == id && v.Activo);
        if (producto == null || variante == null)
            return NotFound(new { message = "Variante activa no encontrada" });

        var total = producto.Variantes.Where(v => v.Activo && v.Id != id)
            .Sum(v => (long)v.Stock) + dto.Stock;
        if (total > int.MaxValue)
            return BadRequest(new { message = "El stock total supera el límite permitido" });

        var stockAnterior = variante.Stock;
        var ahora = DateTimeHelper.GetPeruDateTime();
        variante.Stock = dto.Stock;
        variante.FechaActualizacion = ahora;
        producto.Stock = (int)total;
        producto.FechaActualizacion = ahora;
        if (stockAnterior != dto.Stock)
            ReservasPedido.Registrar(_context, productId, id, null, UsuarioActual(),
                "AjusteManual", dto.Stock - stockAnterior, 0, dto.Motivo?.Trim());

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "El stock cambió. Actualiza la lista e inténtalo de nuevo." });
        }

        _logger.LogInformation("Stock actualizado: Variante {VarianteId} Talla {Talla}: {Anterior} → {Nuevo}",
            id, variante.Talla, stockAnterior, dto.Stock);

        return Ok(new
        {
            variantId = variante.Id,
            size = variante.Talla,
            oldStock = stockAnterior,
            newStock = variante.Stock
        });
    }

    // DELETE: api/products/{productId}/variants/{id}
    [HttpDelete("{id}")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> EliminarVariante(int productId, int id)
    {
        var producto = await _context.Productos.Include(p => p.Variantes)
            .FirstOrDefaultAsync(p => p.Id == productId);
        var variante = producto?.Variantes.FirstOrDefault(v => v.Id == id);

        if (producto == null || variante == null)
            return NotFound(new { message = "Variante no encontrada" });

        if (await _context.DetallesPedido.AnyAsync(d => d.ProductoId == productId &&
            d.VarianteId == id && d.Pedido.EstadoReserva == ReservasPedido.Activa))
            return Conflict(new { message = "La talla tiene unidades reservadas." });

        variante.Activo = false;
        variante.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
        var total = producto.CalcularStockDeVariantesActivas();
        if (total > int.MaxValue)
            return BadRequest(new { message = "El stock total supera el límite permitido" });
        producto.Stock = (int)total;
        producto.FechaActualizacion = variante.FechaActualizacion;
        await _context.SaveChangesAsync();

        return Ok(new { message = $"Talla '{variante.Talla}' desactivada correctamente" });
    }

    private static bool StockInicialDistribuido(Producto producto, IReadOnlyCollection<VarianteProducto> nuevas)
        => producto.Variantes.Count > 0 || producto.Stock == 0 ||
           nuevas.Sum(v => (long)v.Stock) == producto.Stock;

    private Task<bool> HayReservaSinVariante(int productId) =>
        _context.DetallesPedido.AnyAsync(d => d.ProductoId == productId &&
            d.VarianteId == null && d.Pedido.EstadoReserva == ReservasPedido.Activa);

    private int? UsuarioActual()
    {
        var claim = ControllerContext.HttpContext?.User
            .FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    [HttpGet("movements")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> GetMovimientos(int productId, long? antesDe = null) =>
        Ok(await _context.MovimientosInventario.AsNoTracking()
            .Where(m => m.ProductoId == productId && (!antesDe.HasValue || m.Id < antesDe.Value))
            .OrderByDescending(m => m.Id).Take(50).ToListAsync());

    // GET: api/products/{productId}/variants/summary
    [HttpGet("summary")]
    public async Task<ActionResult> GetResumenStock(int productId)
    {
        var producto = await _context.Productos
            .Include(p => p.Variantes)
            .FirstOrDefaultAsync(p => p.Id == productId);

        if (producto == null)
            return NotFound(new { message = "Producto no encontrado" });

        var variantesActivas = producto.Variantes.Where(v => v.Activo).OrderBy(v => v.Talla).ToList();
        var reservas = await _context.DetallesPedido
            .Where(d => d.ProductoId == productId && d.Pedido.EstadoReserva == ReservasPedido.Activa)
            .GroupBy(d => d.VarianteId)
            .Select(g => new { VarianteId = g.Key, Cantidad = g.Sum(d => (long)d.Cantidad) })
            .ToListAsync();
        var totalReservado = reservas.Sum(r => r.Cantidad);
        var disponible = producto.Variantes.Count == 0
            ? producto.Stock : variantesActivas.Sum(v => (long)v.Stock);

        return Ok(new
        {
            productId = producto.Id,
            productName = producto.Nombre,
            brand = producto.Marca,
            totalStock = disponible,
            stockDisponible = disponible,
            stockReservado = totalReservado,
            stockFisico = disponible + totalReservado + producto.Variantes.Where(v => !v.Activo).Sum(v => (long)v.Stock),
            sizesAvailable = variantesActivas.Count(v => v.Stock > 0),
            sizes = variantesActivas.Select(v => new
            {
                variantId = v.Id,
                size = v.Talla,
                stock = v.Stock,
                stockReservado = reservas.FirstOrDefault(r => r.VarianteId == v.Id)?.Cantidad ?? 0,
                stockFisico = v.Stock + (reservas.FirstOrDefault(r => r.VarianteId == v.Id)?.Cantidad ?? 0),
                available = v.Stock > 0,
                status = v.Stock == 0 ? "Agotado" : v.Stock <= 3 ? "Crítico" : v.Stock <= 10 ? "Bajo" : "Normal"
            })
        });
    }
}
