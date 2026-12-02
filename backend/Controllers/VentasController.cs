using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/sales")]
[Authorize(Roles = "Administrador,Vendedor")]
public class VentasController : ControllerBase
{
    private readonly AppDbContext _context;

    public VentasController(AppDbContext context)
    {
        _context = context;
    }

    private IQueryable<Venta> VentasVisibles()
    {
        var query = _context.Ventas.AsQueryable();
        if (!User.IsInRole("Vendedor")) return query;
        return int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)
            ? query.Where(v => v.UsuarioId == actor) : query.Where(v => false);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<VentaDto>>> GetVentas(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        if (pageSize > 100) pageSize = 100;
        if (pageSize < 1) pageSize = 1;
        if (page < 1) page = 1;

        var query = VentasVisibles()
            .Include(s => s.Cliente)
            .Include(s => s.DetallesVenta)
            .ThenInclude(sd => sd.Producto)
            .OrderByDescending(s => s.FechaVenta);

        var total = await VentasVisibles().CountAsync();

        var ventas = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new VentaDto
            {
                Id = s.Id,
                ClienteId = s.ClienteId,
                NombreCliente = s.Cliente.NombreCompleto,
                FechaVenta = s.FechaVenta,
                Total = s.Total,
                MetodoPago = s.MetodoPago,
                MontoRecibido = s.MontoRecibido,
                Vuelto = s.Vuelto,
                Estado = s.Estado,
                Detalles = s.DetallesVenta.Select(sd => new DetalleVentaDto
                {
                    ProductoId = sd.ProductoId,
                    NombreProducto = sd.Producto.Nombre,
                    Cantidad = sd.Cantidad,
                    PrecioUnitario = sd.PrecioUnitario,
                    Subtotal = sd.Subtotal
                }).ToList()
            })
            .ToListAsync();

        return Ok(new
        {
            datos = ventas,
            pagina = page,
            tamanoPagina = pageSize,
            total,
            totalPaginas = (int)Math.Ceiling((double)total / pageSize)
        });
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<VentaDto>> GetVenta(int id)
    {
        var venta = await VentasVisibles()
            .Include(s => s.Cliente)
            .Include(s => s.DetallesVenta)
            .ThenInclude(sd => sd.Producto)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (venta == null)
            return NotFound();

        var ventaDto = new VentaDto
        {
            Id = venta.Id,
            ClienteId = venta.ClienteId,
            NombreCliente = venta.Cliente.NombreCompleto,
            FechaVenta = venta.FechaVenta,
            Total = venta.Total,
            MetodoPago = venta.MetodoPago,
            MontoRecibido = venta.MontoRecibido,
            Vuelto = venta.Vuelto,
            Estado = venta.Estado,
            Detalles = venta.DetallesVenta.Select(sd => new DetalleVentaDto
            {
                ProductoId = sd.ProductoId,
                NombreProducto = sd.Producto.Nombre,
                Cantidad = sd.Cantidad,
                PrecioUnitario = sd.PrecioUnitario,
                Subtotal = sd.Subtotal
            }).ToList()
        };

        return Ok(ventaDto);
    }

    [HttpGet("{id}/receipt")]
    public async Task<IActionResult> GetBoletaVenta(int id, [FromQuery] bool download = false)
    {
        var venta = await VentasVisibles()
            .Include(v => v.Cliente)
            .Include(v => v.Usuario)
            .Include(v => v.DetallesVenta)
            .ThenInclude(d => d.Producto)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (venta == null)
            return NotFound(new { message = "Venta no encontrada" });

        var filePath = BoletaHelper.GenerarBoletaVenta(venta);
        var fileName = Path.GetFileName(filePath);
        var bytes = await System.IO.File.ReadAllBytesAsync(filePath);

        if (download)
            return File(bytes, "text/plain; charset=utf-8", fileName);

        Response.Headers.ContentDisposition = $"inline; filename=\"{fileName}\"";
        return File(bytes, "text/plain; charset=utf-8");
    }

    [HttpPost]
    public async Task<ActionResult<VentaDto>> CrearVenta([FromBody] CrearVentaDto crearDto, [FromHeader(Name = "Idempotency-Key")] string? clave = null)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int usuarioId))
            return Unauthorized();

        if (clave != null && !Guid.TryParseExact(clave, "D", out _))
            return BadRequest(new { message = "Idempotency-Key debe ser un UUID." });
        clave = clave?.ToLowerInvariant();
        var huella = clave == null ? null : Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(crearDto)));

        async Task<ActionResult<VentaDto>?> BuscarReintento()
        {
            if (clave == null) return null;
            var anterior = await _context.Ventas.AsNoTracking()
                .Where(x => x.UsuarioId == usuarioId && x.ClaveIdempotencia == clave)
                .Select(x => new { x.Id, x.HuellaSolicitud })
                .SingleOrDefaultAsync();
            if (anterior == null) return null;
            if (anterior.HuellaSolicitud != huella)
                return Conflict(new { message = "La clave ya corresponde a una solicitud diferente." });
            return await GetVenta(anterior.Id);
        }

        if (await BuscarReintento() is { } reintento) return reintento;

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var cliente = await _context.Clientes.FindAsync(crearDto.ClienteId);
            if (cliente == null)
                return BadRequest(new { message = "Cliente no encontrado" });

            var grupos = crearDto.Detalles.GroupBy(d => (d.ProductoId, d.VarianteId)).ToList();
            if (grupos.Any(g => g.Sum(d => (long)d.Cantidad) > int.MaxValue))
                return BadRequest(new { message = "La cantidad total excede el límite permitido" });

            var detalles = grupos.Select(g => new CrearDetalleVentaDto
            {
                ProductoId = g.Key.ProductoId,
                VarianteId = g.Key.VarianteId,
                Cantidad = g.Sum(d => d.Cantidad)
            }).ToList();

            var productIds = detalles.Select(d => d.ProductoId).Distinct().ToList();
            var productos = await _context.Productos
                .Include(p => p.Variantes.Where(v => v.Activo))
                .Where(p => productIds.Contains(p.Id) && p.Activo)
                .ToListAsync();

            if (productos.Count != productIds.Count)
                return BadRequest(new { message = "Uno o más productos no encontrados o inactivos" });

            // Verificar stock antes de modificar nada
            foreach (var detalle in detalles)
            {
                var producto = productos.First(p => p.Id == detalle.ProductoId);

                if (!detalle.VarianteId.HasValue)
                    return BadRequest(new { message = $"Selecciona una talla para {producto.Nombre}" });

                var variante = producto.Variantes.FirstOrDefault(v => v.Id == detalle.VarianteId.Value);
                if (variante == null)
                    return BadRequest(new { message = $"Talla no encontrada para: {producto.Nombre}" });
                if (variante.Stock < detalle.Cantidad)
                    return BadRequest(new { message = $"Stock insuficiente para {producto.Nombre} talla {variante.Talla}. Disponible: {variante.Stock}" });
            }

            var venta = new Venta
            {
                ClienteId = crearDto.ClienteId,
                UsuarioId = usuarioId,
                ClaveIdempotencia = clave,
                HuellaSolicitud = huella,
                FechaVenta = DateTimeHelper.GetPeruDateTime(),
                FechaCreacion = DateTimeHelper.GetPeruDateTime(),
                Estado = "Completada"
            };

            decimal total = 0;
            foreach (var detalle in detalles)
            {
                var producto = productos.First(p => p.Id == detalle.ProductoId);
                var precioUnitario = producto.PrecioOferta > 0 ? producto.PrecioOferta : producto.Precio;
                var subtotal = precioUnitario * detalle.Cantidad;

                venta.DetallesVenta.Add(new DetalleVenta
                {
                    ProductoId = detalle.ProductoId,
                    VarianteId = detalle.VarianteId,
                    Cantidad = detalle.Cantidad,
                    PrecioUnitario = precioUnitario,
                    CostoUnitarioHistorico = producto.Variantes.First(v => v.Id == detalle.VarianteId!.Value).CostoPromedio,
                    Subtotal = subtotal
                });

                total += subtotal;

            }

            var metodoPago = crearDto.MetodoPago?.Trim().ToLowerInvariant();
            if (metodoPago is not (null or "efectivo" or "yape" or "transferencia"))
                return BadRequest(new { message = "Método de pago no admitido." });

            if (metodoPago == "efectivo")
            {
                if (crearDto.MontoRecibido is not decimal recibido || recibido < total ||
                    recibido > 9999999999999999.99m || decimal.Round(recibido, 2) != recibido)
                    return BadRequest(new { message = "Ingresa un importe recibido válido que cubra el total." });
                venta.MontoRecibido = recibido;
                venta.Vuelto = recibido - total;
            }
            else if (crearDto.MontoRecibido.HasValue)
                return BadRequest(new { message = "El importe recibido solo se registra para efectivo." });

            venta.MetodoPago = metodoPago;
            venta.Total = total;

            foreach (var detalle in venta.DetallesVenta)
            {
                var producto = productos.First(p => p.Id == detalle.ProductoId);
                var variante = producto.Variantes.First(v => v.Id == detalle.VarianteId!.Value);
                variante.Stock -= detalle.Cantidad;
                variante.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
                var stockTotal = producto.CalcularStockDeVariantesActivas();
                if (stockTotal > int.MaxValue)
                    return Conflict(new { message = "El stock total excede el límite permitido. Revisa el inventario por talla." });
                producto.Stock = (int)stockTotal;
                producto.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
            }

            _context.Ventas.Add(venta);
            foreach (var detalle in venta.DetallesVenta)
                NobleStep.Api.Services.ReservasPedido.Registrar(_context, detalle.ProductoId, detalle.VarianteId,
                    null, usuarioId, "Venta", -detalle.Cantidad, 0);
            await _context.SaveChangesAsync();
            if (!string.IsNullOrWhiteSpace(crearDto.IdTransaccion))
            {
                NobleStep.Api.Services.AuditoriaOperacion.Agregar(_context, User, "PAGO_PRESENCIAL", "Venta", venta.Id,
                    System.Text.Json.JsonSerializer.Serialize(new { Metodo = venta.MetodoPago, Referencia = crearDto.IdTransaccion.Trim(), Importe = venta.Total }));
                await _context.SaveChangesAsync();
            }
            await transaction.CommitAsync();

            // Cargar navegaciones para la respuesta
            await _context.Entry(venta).Reference(s => s.Cliente).LoadAsync();
            await _context.Entry(venta).Collection(s => s.DetallesVenta).LoadAsync();
            foreach (var detalle in venta.DetallesVenta)
            {
                await _context.Entry(detalle).Reference(sd => sd.Producto).LoadAsync();
            }

            var ventaDto = new VentaDto
            {
                Id = venta.Id,
                ClienteId = venta.ClienteId,
                NombreCliente = venta.Cliente.NombreCompleto,
                FechaVenta = venta.FechaVenta,
                Total = venta.Total,
                MetodoPago = venta.MetodoPago,
                MontoRecibido = venta.MontoRecibido,
                Vuelto = venta.Vuelto,
                Estado = venta.Estado,
                Detalles = venta.DetallesVenta.Select(sd => new DetalleVentaDto
                {
                    ProductoId = sd.ProductoId,
                    NombreProducto = sd.Producto.Nombre,
                    Cantidad = sd.Cantidad,
                    PrecioUnitario = sd.PrecioUnitario,
                    Subtotal = sd.Subtotal
                }).ToList()
            };

            // Generar boleta simple en archivo .txt (no bloquea la operación de venta)
            try
            {
                BoletaHelper.GenerarBoletaVenta(venta);
            }
            catch
            {
                // Si falla la boleta, no se revierte la venta.
            }

            return CreatedAtAction(nameof(GetVenta), new { id = venta.Id }, ventaDto);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            if (await BuscarReintento() is { } existente) return existente;
            return Conflict(new { message = "El stock cambió durante la venta. Actualiza las cantidades e inténtalo de nuevo." });
        }
        catch (DbUpdateException ex) when (clave != null && ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        {
            await transaction.RollbackAsync();
            if (await BuscarReintento() is { } existente) return existente;
            return Conflict(new { message = "La operación ya fue registrada o está en curso." });
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    [HttpGet("reports/by-date")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> GetVentasPorFecha([FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate)
    {
        var query = _context.Ventas.AsQueryable();

        if (startDate.HasValue)
            query = query.Where(s => s.FechaVenta >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(s => s.FechaVenta <= endDate.Value);

        var ventas = await query
            .Include(s => s.Cliente)
            .Where(s => s.Estado == "Completada")
            .OrderByDescending(s => s.FechaVenta)
            .Select(s => new
            {
                s.Id,
                s.FechaVenta,
                NombreCliente = s.Cliente.NombreCompleto,
                s.Total,
                s.Estado
            })
            .ToListAsync();

        var totalVentas = ventas.Sum(s => s.Total);

        return Ok(new
        {
            sales = ventas,
            totalSales = totalVentas,
            count = ventas.Count
        });
    }

    [HttpGet("reports/best-selling")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> GetProductosMasVendidos([FromQuery] int limit = 10)
    {
        var masVendidos = await _context.DetallesVenta
            .Include(sd => sd.Producto)
            .GroupBy(sd => new { sd.ProductoId, sd.Producto.Nombre })
            .Select(g => new
            {
                ProductId = g.Key.ProductoId,
                ProductName = g.Key.Nombre,
                TotalQuantity = g.Sum(sd => sd.Cantidad),
                TotalRevenue = g.Sum(sd => sd.Subtotal)
            })
            .OrderByDescending(x => x.TotalQuantity)
            .Take(limit)
            .ToListAsync();

        return Ok(masVendidos);
    }

    [HttpGet("reports/total")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> GetTotalVentas()
    {
        var totalVentas = await _context.Ventas
            .Where(s => s.Estado == "Completada")
            .SumAsync(s => s.Total);

        var totalCount = await _context.Ventas
            .Where(s => s.Estado == "Completada")
            .CountAsync();

        return Ok(new
        {
            totalSales = totalVentas,
            totalCount
        });
    }
}
