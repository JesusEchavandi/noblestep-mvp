using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;

namespace NobleStep.Api.Controllers;

[Authorize(Roles = "Administrador")]
[ApiController]
[Route("api/purchases")]
public class ComprasController : ControllerBase
{
    private readonly AppDbContext _context;

    public ComprasController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CompraDto>>> GetCompras()
    {
        var compras = await _context.Compras
            .Include(p => p.Proveedor)
            .Include(p => p.Detalles)
                .ThenInclude(d => d.Producto)
            .Include(p => p.Detalles)
                .ThenInclude(d => d.Variante)
            .OrderByDescending(p => p.FechaCompra)
            .Select(p => new CompraDto
            {
                Id = p.Id,
                ProveedorId = p.ProveedorId,
                NombreProveedor = p.Proveedor.RazonSocial,
                FechaCompra = p.FechaCompra,
                NumeroFactura = p.NumeroFactura,
                TipoDocumentoProveedor = p.TipoDocumentoProveedor,
                NumeroDocumentoProveedor = p.NumeroDocumentoProveedor,
                Total = p.Total,
                Estado = p.Estado,
                Notas = p.Notas,
                Detalles = p.Detalles.Select(d => new DetalleCompraDto
                {
                    Id = d.Id,
                    ProductoId = d.ProductoId,
                    NombreProducto = d.Producto != null ? d.Producto.Nombre : "—",
                    VarianteId = d.VarianteId,
                    Talla = d.Variante != null ? d.Variante.Talla : null,
                    Cantidad = d.Cantidad,
                    CostoUnitario = d.CostoUnitario,
                    Subtotal = d.Subtotal
                }).ToList() ?? new List<DetalleCompraDto>()
            })
            .ToListAsync();

        return Ok(compras);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<CompraDto>> GetCompra(int id)
    {
        var compra = await _context.Compras
            .Include(p => p.Proveedor)
            .Include(p => p.Detalles)
                .ThenInclude(d => d.Producto)
            .Include(p => p.Detalles)
                .ThenInclude(d => d.Variante)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (compra == null)
        {
            return NotFound(new { message = "Compra no encontrada" });
        }

        var compraDto = new CompraDto
        {
            Id = compra.Id,
            ProveedorId = compra.ProveedorId,
            NombreProveedor = compra.Proveedor.RazonSocial,
            FechaCompra = compra.FechaCompra,
            NumeroFactura = compra.NumeroFactura,
            TipoDocumentoProveedor = compra.TipoDocumentoProveedor,
            NumeroDocumentoProveedor = compra.NumeroDocumentoProveedor,
            Total = compra.Total,
            Estado = compra.Estado,
            Notas = compra.Notas,
            Detalles = compra.Detalles.Select(d => new DetalleCompraDto
            {
                Id = d.Id,
                ProductoId = d.ProductoId,
                NombreProducto = d.Producto != null ? d.Producto.Nombre : "—",
                VarianteId = d.VarianteId,
                Talla = d.Variante?.Talla,
                Cantidad = d.Cantidad,
                CostoUnitario = d.CostoUnitario,
                Subtotal = d.Subtotal
            }).ToList() ?? new List<DetalleCompraDto>()
        };

        return Ok(compraDto);
    }

    /// <summary>
    /// Genera el siguiente número de compra correlativo: COMP-0001, COMP-0002, etc.
    /// </summary>
    private async Task<string> GenerarNumeroCompra()
    {
        var ultimaCompra = await _context.Compras
            .Where(c => c.NumeroFactura.StartsWith("COMP-"))
            .OrderByDescending(c => c.NumeroFactura)
            .Select(c => c.NumeroFactura)
            .FirstOrDefaultAsync();

        int siguiente = 1;
        if (ultimaCompra != null && ultimaCompra.Length > 5)
        {
            var parteNumerica = ultimaCompra.Substring(5);
            if (int.TryParse(parteNumerica, out int ultimo))
                siguiente = ultimo + 1;
        }

        return $"COMP-{siguiente:D4}";
    }

    [HttpGet("next-number")]
    [Authorize(Roles = "Administrador,Vendedor")]
    public async Task<ActionResult<object>> GetSiguienteNumero()
    {
        var numero = await GenerarNumeroCompra();
        return Ok(new { numeroCompra = numero });
    }

    [HttpPost]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<CompraDto>> CrearCompra(CrearCompraDto dto, [FromHeader(Name = "Idempotency-Key")] string? clave = null)
    {
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int usuarioId))
            return Unauthorized(new { message = "Usuario no autenticado" });

        if (clave != null && !Guid.TryParseExact(clave, "D", out _))
            return BadRequest(new { message = "Idempotency-Key debe ser un UUID." });
        clave = clave?.ToLowerInvariant();
        var huella = clave == null ? null : Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(dto)));

        async Task<ActionResult<CompraDto>?> BuscarReintento()
        {
            if (clave == null) return null;
            var anterior = await _context.Compras.AsNoTracking()
                .Where(x => x.UsuarioId == usuarioId && x.ClaveIdempotencia == clave)
                .Select(x => new { x.Id, x.HuellaSolicitud })
                .SingleOrDefaultAsync();
            if (anterior == null) return null;
            if (anterior.HuellaSolicitud != huella)
                return Conflict(new { message = "La clave ya corresponde a una solicitud diferente." });
            return await GetCompra(anterior.Id);
        }

        if (await BuscarReintento() is { } reintento) return reintento;

        var proveedor = await _context.Proveedores.FindAsync(dto.ProveedorId);
        if (proveedor == null)
            return BadRequest(new { message = "Proveedor no encontrado" });

        var tipoDocumento = dto.TipoDocumentoProveedor?.Trim().ToUpperInvariant();
        var numeroDocumento = dto.NumeroDocumentoProveedor?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(tipoDocumento) != string.IsNullOrEmpty(numeroDocumento) ||
            (tipoDocumento?.Length ?? 0) > 20 || (numeroDocumento?.Length ?? 0) > 60)
            return BadRequest(new { message = "Indica el tipo y número del documento del proveedor (máximo 20 y 60 caracteres)." });

        if (!string.IsNullOrEmpty(numeroDocumento) && await _context.Compras.AnyAsync(c =>
            c.ProveedorId == dto.ProveedorId && c.TipoDocumentoProveedor == tipoDocumento &&
            c.NumeroDocumentoProveedor == numeroDocumento))
            return Conflict(new { message = "Ese documento del proveedor ya está registrado." });

        // Generar número de compra automáticamente
        var numeroCompra = await GenerarNumeroCompra();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var productIds = dto.Detalles.Select(d => d.ProductoId).Distinct().ToList();
            var productos = await _context.Productos
                .Include(p => p.Variantes)
                .Where(p => productIds.Contains(p.Id))
                .ToListAsync();

            var reservadas = await _context.DetallesPedido
                .Where(d => productIds.Contains(d.ProductoId) && d.Pedido.EstadoReserva == "Activa")
                .GroupBy(d => new { d.ProductoId, d.VarianteId })
                .Select(g => new { g.Key.ProductoId, g.Key.VarianteId, Cantidad = g.Sum(d => (long)d.Cantidad) })
                .ToListAsync();
            var reservasPorUnidad = reservadas.ToDictionary(r => (r.ProductoId, r.VarianteId), r => r.Cantidad);

            decimal total = 0;
            var detallesCompra = new List<DetalleCompra>();
            var ahora = DateTimeHelper.GetPeruDateTime();

            foreach (var detalle in dto.Detalles)
            {
                var producto = productos.FirstOrDefault(p => p.Id == detalle.ProductoId);
                if (producto == null)
                    return BadRequest(new { message = $"Producto con ID {detalle.ProductoId} no encontrado" });

                if (detalle.CostoUnitario > 999999999999.999999m ||
                    decimal.Round(detalle.CostoUnitario, 2) != detalle.CostoUnitario)
                    return BadRequest(new { message = "El costo unitario debe tener hasta dos decimales y estar dentro del límite permitido." });
                var subtotal = detalle.Cantidad * detalle.CostoUnitario;
                total += subtotal;

                VarianteProducto? variante = null;

                if (detalle.VarianteId.HasValue)
                {
                    variante = producto.Variantes.FirstOrDefault(v => v.Id == detalle.VarianteId.Value && v.Activo);
                    if (variante == null)
                        return BadRequest(new { message = $"Variante ID {detalle.VarianteId} no encontrada para el producto '{producto.Nombre}'" });
                }
                else if (!string.IsNullOrWhiteSpace(detalle.Talla))
                {
                    variante = producto.Variantes.FirstOrDefault(v => v.Talla == detalle.Talla.Trim());
                    if (variante is { Activo: false })
                        return BadRequest(new { message = "No se puede recibir mercadería para una talla inactiva" });
                    if (variante == null)
                    {
                        if (producto.Variantes.Count == 0 && await _context.DetallesPedido.AnyAsync(d =>
                            d.ProductoId == producto.Id && d.VarianteId == null &&
                            d.Pedido.EstadoReserva == NobleStep.Api.Services.ReservasPedido.Activa))
                            return Conflict(new { message = "Resuelve las reservas sin talla antes de crear la primera variante." });

                        if (producto.Variantes.Count == 0 && producto.Stock > 0 &&
                            !string.Equals(producto.Talla, detalle.Talla.Trim(), StringComparison.OrdinalIgnoreCase))
                            return BadRequest(new { message = "Registra primero la talla del stock existente" });

                        variante = new VarianteProducto
                        {
                            ProductoId = producto.Id,
                            Talla = detalle.Talla.Trim(),
                            Stock = producto.Variantes.Count == 0 ? producto.Stock : 0,
                            CostoPromedio = producto.Variantes.Count == 0 ? producto.CostoPromedio : null,
                            Activo = true,
                            FechaCreacion = ahora
                        };
                        _context.VariantesProducto.Add(variante);
                        producto.Variantes.Add(variante);
                    }
                }

                if (variante == null)
                    return BadRequest(new { message = "Selecciona una talla activa o especifica una talla para recibir mercadería." });

                if ((long)variante.Stock + detalle.Cantidad > int.MaxValue)
                    return BadRequest(new { message = "El stock de la talla excede el límite permitido" });
                var unidadesFisicas = variante.Stock +
                    reservasPorUnidad.GetValueOrDefault((producto.Id, variante.Id));
                variante.CostoPromedio = CostosInventario.PromediarRecepcion(
                    unidadesFisicas, variante.CostoPromedio, detalle.Cantidad, detalle.CostoUnitario);
                variante.Stock += detalle.Cantidad;
                variante.FechaActualizacion = ahora;

                if (producto.Variantes.Any())
                {
                    var stockTotal = producto.CalcularStockDeVariantesActivas();
                    if (stockTotal > int.MaxValue)
                        return BadRequest(new { message = "El stock total excede el límite permitido" });
                    producto.Stock = (int)stockTotal;
                }

                producto.FechaActualizacion = ahora;

                detallesCompra.Add(new DetalleCompra
                {
                    ProductoId = detalle.ProductoId,
                    VarianteId = variante?.Id,
                    Variante = variante,
                    Cantidad = detalle.Cantidad,
                    CostoUnitario = detalle.CostoUnitario,
                    Subtotal = subtotal
                });
            }

            var compra = new Compra
            {
                ProveedorId = dto.ProveedorId,
                UsuarioId = usuarioId,
                ClaveIdempotencia = clave,
                HuellaSolicitud = huella,
                FechaCompra = DateTimeHelper.ConvertToPeruTime(dto.FechaCompra),
                NumeroFactura = numeroCompra,
                TipoDocumentoProveedor = string.IsNullOrEmpty(tipoDocumento) ? null : tipoDocumento,
                NumeroDocumentoProveedor = string.IsNullOrEmpty(numeroDocumento) ? null : numeroDocumento,
                Total = total,
                Estado = "Completada",
                Notas = dto.Notas,
                Detalles = detallesCompra,
                FechaCreacion = ahora
            };

            _context.Compras.Add(compra);
            await _context.SaveChangesAsync();
            foreach (var detalle in compra.Detalles)
                NobleStep.Api.Services.ReservasPedido.Registrar(_context, detalle.ProductoId, detalle.VarianteId,
                    null, usuarioId, "Compra", detalle.Cantidad, 0);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            await _context.Entry(compra).Reference(p => p.Proveedor).LoadAsync();
            await _context.Entry(compra).Collection(p => p.Detalles)
                .Query().Include(d => d.Producto).LoadAsync();

            var compraDto = new CompraDto
            {
                Id = compra.Id,
                ProveedorId = compra.ProveedorId,
                NombreProveedor = compra.Proveedor.RazonSocial,
                FechaCompra = compra.FechaCompra,
                NumeroFactura = compra.NumeroFactura,
                TipoDocumentoProveedor = compra.TipoDocumentoProveedor,
                NumeroDocumentoProveedor = compra.NumeroDocumentoProveedor,
                Total = compra.Total,
                Estado = compra.Estado,
                Notas = compra.Notas,
                Detalles = compra.Detalles.Select(d => new DetalleCompraDto
                {
                    Id = d.Id,
                    ProductoId = d.ProductoId,
                    NombreProducto = d.Producto != null ? d.Producto.Nombre : "—",
                    VarianteId = d.VarianteId,
                    Talla = d.Variante?.Talla,
                    Cantidad = d.Cantidad,
                    CostoUnitario = d.CostoUnitario,
                    Subtotal = d.Subtotal
                }).ToList()
            };

            return CreatedAtAction(nameof(GetCompra), new { id = compra.Id }, compraDto);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            if (await BuscarReintento() is { } existente) return existente;
            return Conflict(new { message = "El inventario cambió durante la recepción. Actualiza la lista antes de reintentar." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        {
            await transaction.RollbackAsync();
            if (await BuscarReintento() is { } existente) return existente;
            return Conflict(new { message = "El número interno o el documento del proveedor ya existe. Actualiza la lista antes de reintentar." });
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    [HttpGet("Summary")]
    public async Task<ActionResult<object>> GetResumenCompras()
    {
        var totalCompras = await _context.Compras
            .Where(p => p.Estado == "Completada" || p.Estado == "Completed")
            .SumAsync(p => (decimal?)p.Total) ?? 0;

        var totalCount = await _context.Compras
            .Where(p => p.Estado == "Completada" || p.Estado == "Completed")
            .CountAsync();

        return Ok(new
        {
            totalPurchases = totalCompras,
            totalCount
        });
    }

    [HttpGet("ByDateRange")]
    public async Task<ActionResult<object>> GetComprasPorRangoFecha([FromQuery] DateTime startDate, [FromQuery] DateTime endDate)
    {
        var compras = await _context.Compras
            .Include(p => p.Proveedor)
            .Where(p => p.FechaCompra >= startDate && p.FechaCompra <= endDate)
            .OrderByDescending(p => p.FechaCompra)
            .Select(p => new CompraDto
            {
                Id = p.Id,
                ProveedorId = p.ProveedorId,
                NombreProveedor = p.Proveedor.RazonSocial,
                FechaCompra = p.FechaCompra,
                NumeroFactura = p.NumeroFactura,
                TipoDocumentoProveedor = p.TipoDocumentoProveedor,
                NumeroDocumentoProveedor = p.NumeroDocumentoProveedor,
                Total = p.Total,
                Estado = p.Estado,
                Notas = p.Notas
            })
            .ToListAsync();

        var totalCompras = compras.Sum(p => p.Total);

        return Ok(new
        {
            purchases = compras,
            totalPurchases = totalCompras
        });
    }
}
