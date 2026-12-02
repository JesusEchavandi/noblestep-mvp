using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[Authorize(Roles = "Administrador")]
[ApiController]
[Route("api/admin/ecommerce-orders")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminPedidosEcommerceController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<AdminPedidosEcommerceController> _logger;
    private readonly IServicioCorreo _servicioCorreo;

    public AdminPedidosEcommerceController(
        AppDbContext context,
        ILogger<AdminPedidosEcommerceController> logger,
        IServicioCorreo servicioCorreo)
    {
        _context = context;
        _logger = logger;
        _servicioCorreo = servicioCorreo;
    }

    // GET: api/admin/ecommerce-orders
    [HttpGet]
    public async Task<ActionResult<List<RespuestaPedidoDto>>> GetTodosPedidos(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? status = null,
        [FromQuery] string? paymentStatus = null,
        [FromQuery] string? paymentMethod = null,
        [FromQuery] string? searchTerm = null,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50)
    {
        try
        {
            var query = _context.Pedidos
                .AsNoTracking()
                .Include(o => o.DetallesPedido)
                .AsSplitQuery();

            if (startDate.HasValue)
                query = query.Where(o => o.FechaPedido >= startDate.Value);

            if (endDate.HasValue)
                query = query.Where(o => o.FechaPedido <= endDate.Value.AddDays(1));

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(o => o.EstadoPedido == status);

            if (!string.IsNullOrWhiteSpace(paymentStatus))
                query = query.Where(o => o.EstadoPago == paymentStatus);

            if (!string.IsNullOrWhiteSpace(paymentMethod))
                query = query.Where(o => o.MetodoPago == paymentMethod);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                query = query.Where(o =>
                    o.NumeroPedido.Contains(searchTerm) ||
                    o.NombreCompletoCliente.Contains(searchTerm) ||
                    o.CorreoCliente.Contains(searchTerm) ||
                    o.TelefonoCliente.Contains(searchTerm));
            }

            pageNumber = Math.Max(1, pageNumber);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var total = await query.CountAsync();
            if (ControllerContext.HttpContext is { } http)
            {
                http.Response.Headers["X-Total-Count"] = total.ToString(System.Globalization.CultureInfo.InvariantCulture);
                http.Response.Headers["X-Page"] = pageNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
                http.Response.Headers["X-Page-Size"] = pageSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            var pedidos = await query.OrderByDescending(o => o.FechaPedido).ThenByDescending(o => o.Id)
                .Skip((int)Math.Min((long)(pageNumber - 1) * pageSize, int.MaxValue)).Take(pageSize).ToListAsync();

            var limiteAlerta = DateTime.UtcNow.AddHours(-48);
            var idsPagina = pedidos.Select(p => p.Id).ToArray();
            var alertas = await _context.MovimientosPagoPedido.Where(m => idsPagina.Contains(m.PedidoId) && m.Tipo == "Cobro" && m.CreadoUtc <= limiteAlerta)
                .Select(m => m.PedidoId).Distinct().ToListAsync();
            var response = pedidos.Select(pedido => new RespuestaPedidoDto
            {
                Id = pedido.Id,
                NumeroPedido = pedido.NumeroPedido,
                NombreCompletoCliente = pedido.NombreCompletoCliente,
                CorreoCliente = pedido.CorreoCliente,
                TelefonoCliente = pedido.TelefonoCliente,
                DireccionCliente = pedido.DireccionCliente,
                CiudadCliente = pedido.CiudadCliente,
                DistritoCliente = pedido.DistritoCliente,
                ReferenciaCliente = pedido.ReferenciaCliente,
                Subtotal = pedido.Subtotal,
                CostoEnvio = pedido.CostoEnvio,
                Total = pedido.Total,
                MetodoPago = pedido.MetodoPago,
                EstadoPago = pedido.EstadoPago,
                EstadoPedido = pedido.EstadoPedido,
                UrlComprobantePago = pedido.UrlComprobantePago,
                NotasAdmin = pedido.NotasAdmin,
                TipoComprobante = pedido.TipoComprobante,
                NombreEmpresa = pedido.RazonSocialEmpresa,
                RucEmpresa = pedido.RucEmpresa,
                FechaPedido = pedido.FechaPedido,
                FechaEntrega = pedido.FechaEntregado,
                AlertaPagoSinPreparar = pedido.EstadoPago == EstadoPago.Pagado && (pedido.EstadoPedido is "Pendiente" or "Confirmado") && alertas.Contains(pedido.Id),
                ConfirmadoUtc = pedido.ConfirmadoUtc,
                DespachoProgramadoUtc = pedido.DespachoProgramadoUtc,
                Items = pedido.DetallesPedido.Select(od => new RespuestaDetallePedidoDto
                {
                    Id = od.Id,
                    ProductoId = od.ProductoId,
                    NombreProducto = od.NombreProducto,
                    CodigoProducto = od.CodigoProducto,
                    TallaProducto = od.TallaProducto,
                    Cantidad = od.Cantidad,
                    PrecioUnitario = od.PrecioUnitario,
                    Subtotal = od.Subtotal
                }).ToList()
            }).ToList();

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo pedidos del e-commerce");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // PUT: api/admin/ecommerce-orders/{id}/status
    [HttpPut("{id}/status")]
    public async Task<ActionResult> ActualizarEstadoPedido(int id, [FromBody] ActualizarEstadoPedidoDto dto)
    {
        try
        {
            var pedido = await _context.Pedidos.FindAsync(id);

            if (pedido == null)
            {
                return NotFound(new { message = "Pedido no encontrado" });
            }

            if (!string.IsNullOrWhiteSpace(dto.EstadoPedido) &&
                dto.EstadoPedido is not ("Pendiente" or "Confirmado" or "EnPreparacion" or "Enviado" or "Entregado" or "Cancelado" or "IncidenciaEntrega" or "Devuelto"))
                return BadRequest(new { message = "Estado de pedido inválido" });

            if (!string.IsNullOrWhiteSpace(dto.EstadoPago) &&
                dto.EstadoPago is not ("Pendiente" or "Pagado" or "Fallido" or "Reembolsado"))
                return BadRequest(new { message = "Estado de pago inválido" });

            var estadoPedido = string.IsNullOrWhiteSpace(dto.EstadoPedido) ? pedido.EstadoPedido : dto.EstadoPedido;
            var estadoAnterior = pedido.EstadoPedido;
            if (!string.IsNullOrWhiteSpace(dto.EstadoPago) && dto.EstadoPago != pedido.EstadoPago)
                return Conflict(new { message = "Registra el cobro, rechazo o reembolso mediante la operación de pagos." });

            if (estadoPedido != pedido.EstadoPedido && !TransicionPermitida(pedido.EstadoPedido, estadoPedido))
                return Conflict(new { message = "La transición solicitada no está disponible para el pedido." });

            if (ReservasPedido.EsVencida(pedido) && estadoPedido != EstadoPedido.Cancelado)
                return Conflict(new { message = "La reserva ya venció." });

            if (pedido.MetodoPago == "efectivo" && estadoPedido == EstadoPedido.Enviado &&
                pedido.EstadoPedido is not (EstadoPedido.EnPreparacion or EstadoPedido.EnProceso or EstadoPedido.Enviado or EstadoPedido.IncidenciaEntrega))
                return Conflict(new { message = "Confirma el pedido contraentrega antes de despacharlo." });

            if ((estadoPedido == EstadoPedido.Entregado ||
                 (estadoPedido == EstadoPedido.Enviado && pedido.MetodoPago != "efectivo")) &&
                pedido.EstadoPago != EstadoPago.Pagado)
                return Conflict(new { message = "Confirma el pago antes de despachar o entregar el pedido." });

            if (estadoPedido == EstadoPedido.Confirmado && pedido.EstadoPedido != estadoPedido &&
                pedido.MetodoPago == "efectivo" && pedido.EstadoReserva == ReservasPedido.Activa)
            {
                var ahora = DateTimeOffset.UtcNow;
                if (dto.DespachoProgramado is not { } despacho || despacho < ahora || despacho > ahora.AddDays(7))
                    return BadRequest(new { message = "Programa el despacho dentro de los próximos siete días." });
                pedido.DespachoProgramadoUtc = despacho.UtcDateTime;
                pedido.ReservaHastaUtc = despacho.UtcDateTime.AddHours(24);
            }

            if (estadoPedido == EstadoPedido.Devuelto && pedido.EstadoPedido != estadoPedido &&
                (!dto.ReponerDevueltos.HasValue ||
                 (dto.ReponerDevueltos.Value && pedido.EstadoReserva == null)))
                return BadRequest(new { message = "Indica si se repone el inventario. Las devoluciones históricas necesitan ajuste manual." });

            if (!string.IsNullOrWhiteSpace(dto.EstadoPedido))
            {
                var actor = ControllerContext.HttpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                await ReservasPedido.CambiarEstadoAsync(_context, pedido, estadoPedido,
                    int.TryParse(actor, out var usuarioId) ? usuarioId : null,
                    dto.ReponerDevueltos ?? false);

                if (estadoPedido == EstadoPedido.Confirmado && pedido.ConfirmadoUtc == null)
                    pedido.ConfirmadoUtc = DateTime.UtcNow;
                if (estadoPedido == EstadoPedido.EnPreparacion && pedido.FechaProcesado == null)
                {
                    pedido.FechaProcesado = DateTimeHelper.GetPeruDateTime();
                }
                else if (dto.EstadoPedido == Helpers.EstadoPedido.Enviado && pedido.FechaEnviado == null)
                {
                    pedido.FechaEnviado = DateTimeHelper.GetPeruDateTime();
                }
                else if (dto.EstadoPedido == Helpers.EstadoPedido.Entregado && pedido.FechaEntregado == null)
                {
                    pedido.FechaEntregado = DateTimeHelper.GetPeruDateTime();
                }
            }

            if (!string.IsNullOrWhiteSpace(dto.NotasAdmin))
            {
                pedido.NotasAdmin = dto.NotasAdmin;
            }

            pedido.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
            if (pedido.EstadoPedido != estadoAnterior)
                AuditoriaOperacion.Agregar(_context, ControllerContext.HttpContext?.User,
                    "CambiarEstado", "Pedido", pedido.Id, $"{estadoAnterior} → {pedido.EstadoPedido}");
            if (pedido.EstadoPedido != estadoAnterior) NotificacionesPedido.Encolar(_context, pedido);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Pedido {NumeroPedido} actualizado", pedido.NumeroPedido);
            return Ok(new { message = "Pedido actualizado exitosamente" });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "El pedido cambió. Actualiza la lista e inténtalo de nuevo." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error actualizando pedido {PedidoId}", id);
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    private static bool TransicionPermitida(string desde, string hacia) => desde switch
    {
        EstadoPedido.Pendiente => hacia is EstadoPedido.Confirmado or EstadoPedido.Cancelado,
        EstadoPedido.Confirmado => hacia is EstadoPedido.EnPreparacion or EstadoPedido.Cancelado,
        EstadoPedido.EnPreparacion => hacia is EstadoPedido.Enviado or EstadoPedido.Cancelado,
        EstadoPedido.EnProceso => hacia is EstadoPedido.EnPreparacion or EstadoPedido.Enviado or EstadoPedido.Cancelado,
        EstadoPedido.Enviado => hacia is EstadoPedido.Entregado or EstadoPedido.IncidenciaEntrega,
        EstadoPedido.IncidenciaEntrega => hacia is EstadoPedido.Enviado or EstadoPedido.Devuelto,
        EstadoPedido.Entregado => hacia == EstadoPedido.Devuelto,
        _ => false
    };

    // GET: api/admin/ecommerce-orders/{id}
    [HttpGet("{id}")]
    public async Task<ActionResult<RespuestaPedidoDto>> GetPedidoPorId(int id)
    {
        try
        {
            var pedido = await _context.Pedidos
                .Include(o => o.DetallesPedido)
                .ThenInclude(od => od.Producto)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (pedido == null)
            {
                return NotFound(new { message = "Pedido no encontrado" });
            }

            var response = new RespuestaPedidoDto
            {
                Id = pedido.Id,
                NumeroPedido = pedido.NumeroPedido,
                NombreCompletoCliente = pedido.NombreCompletoCliente,
                CorreoCliente = pedido.CorreoCliente,
                TelefonoCliente = pedido.TelefonoCliente,
                DireccionCliente = pedido.DireccionCliente,
                CiudadCliente = pedido.CiudadCliente,
                DistritoCliente = pedido.DistritoCliente,
                ReferenciaCliente = pedido.ReferenciaCliente,
                Subtotal = pedido.Subtotal,
                CostoEnvio = pedido.CostoEnvio,
                Total = pedido.Total,
                MetodoPago = pedido.MetodoPago,
                EstadoPago = pedido.EstadoPago,
                EstadoPedido = pedido.EstadoPedido,
                UrlComprobantePago = pedido.UrlComprobantePago,
                NotasAdmin = pedido.NotasAdmin,
                TipoComprobante = pedido.TipoComprobante,
                NombreEmpresa = pedido.RazonSocialEmpresa,
                RucEmpresa = pedido.RucEmpresa,
                FechaPedido = pedido.FechaPedido,
                FechaEntrega = pedido.FechaEntregado,
                ConfirmadoUtc = pedido.ConfirmadoUtc,
                DespachoProgramadoUtc = pedido.DespachoProgramadoUtc,
                Items = pedido.DetallesPedido.Select(od => new RespuestaDetallePedidoDto
                {
                    Id = od.Id,
                    ProductoId = od.ProductoId,
                    NombreProducto = od.NombreProducto,
                    CodigoProducto = od.CodigoProducto,
                    TallaProducto = od.TallaProducto,
                    Cantidad = od.Cantidad,
                    PrecioUnitario = od.PrecioUnitario,
                    Subtotal = od.Subtotal
                }).ToList()
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo pedido {PedidoId}", id);
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // GET: api/admin/ecommerce-orders/{id}/receipt
    [HttpGet("{id}/receipt")]
    public async Task<IActionResult> GetBoletaPedidoAdmin(int id, [FromQuery] bool download = false)
    {
        try
        {
            var pedido = await _context.Pedidos
                .Include(o => o.DetallesPedido)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (pedido == null)
                return NotFound(new { message = "Pedido no encontrado" });

            var filePath = BoletaHelper.GenerarBoletaPedido(pedido);
            var fileName = Path.GetFileName(filePath);
            var bytes = await System.IO.File.ReadAllBytesAsync(filePath);

            if (download)
                return File(bytes, "text/plain; charset=utf-8", fileName);

            Response.Headers.ContentDisposition = $"inline; filename=\"{fileName}\"";
            return File(bytes, "text/plain; charset=utf-8");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo boleta de pedido admin {PedidoId}", id);
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // GET: api/admin/ecommerce-orders/export
    [HttpGet("export")]
    public async Task<ActionResult> ExportarPedidos(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? status = null)
    {
        try
        {
            var query = _context.Pedidos
                .Include(o => o.DetallesPedido)
                .ThenInclude(od => od.Producto)
                .AsQueryable();

            if (startDate.HasValue)
                query = query.Where(o => o.FechaPedido >= startDate.Value);

            if (endDate.HasValue)
                query = query.Where(o => o.FechaPedido <= endDate.Value.AddDays(1));

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(o => o.EstadoPedido == status);

            var pedidos = await query.OrderByDescending(o => o.FechaPedido).ToListAsync();

            // Generar CSV con sanitización contra CSV Injection
            static string SanitizeCsvCell(string? value)
            {
                if (string.IsNullOrEmpty(value)) return string.Empty;
                var trimmed = value.Trim();
                return (trimmed.StartsWith('=') || trimmed.StartsWith('+') ||
                        trimmed.StartsWith('-') || trimmed.StartsWith('@'))
                    ? "'" + trimmed
                    : trimmed;
            }

            var csv = new System.Text.StringBuilder();
            csv.AppendLine("Número,Fecha,Cliente,Email,Teléfono,Total,Método Pago,Estado Pago,Estado Pedido");

            foreach (var pedido in pedidos)
            {
                csv.AppendLine(string.Join(",",
                    $"\"{SanitizeCsvCell(pedido.NumeroPedido)}\"",
                    $"\"{pedido.FechaPedido:yyyy-MM-dd HH:mm}\"",
                    $"\"{SanitizeCsvCell(pedido.NombreCompletoCliente)}\"",
                    $"\"{SanitizeCsvCell(pedido.CorreoCliente)}\"",
                    $"\"{SanitizeCsvCell(pedido.TelefonoCliente)}\"",
                    $"\"{pedido.Total:F2}\"",
                    $"\"{SanitizeCsvCell(pedido.MetodoPago)}\"",
                    $"\"{SanitizeCsvCell(pedido.EstadoPago)}\"",
                    $"\"{SanitizeCsvCell(pedido.EstadoPedido)}\""
                ));
            }

            var bytes = System.Text.Encoding.UTF8.GetBytes(csv.ToString());
            return File(bytes, "text/csv", $"orders_{DateTimeHelper.GetPeruDateTime():yyyyMMdd}.csv");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exportando pedidos");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }
}
