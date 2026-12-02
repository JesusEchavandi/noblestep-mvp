using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/ecommerce/orders")]
public class PedidosController : ControllerBase
{
    private static readonly Regex NombreRegex = new(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,120}$", RegexOptions.Compiled);
    private static readonly Regex TelefonoRegex = new(@"^\d{9}$", RegexOptions.Compiled);
    private static readonly Regex RucRegex = new(@"^(10|20)\d{9}$", RegexOptions.Compiled);

    private readonly AppDbContext _context;
    private readonly IServicioCorreo _servicioCorreo;
    private readonly ILogger<PedidosController> _logger;
    private readonly IWebHostEnvironment? _entorno;
    private readonly IConfiguration? _configuracion;
    private readonly CotizacionCheckout? _cotizaciones;
    private readonly VerificacionCheckoutService _verificacion;

    public PedidosController(
        AppDbContext context,
        IServicioCorreo servicioCorreo,
        ILogger<PedidosController> logger,
        VerificacionCheckoutService verificacion,
        IWebHostEnvironment? entorno = null,
        IConfiguration? configuracion = null,
        CotizacionCheckout? cotizaciones = null)
    {
        _context = context;
        _servicioCorreo = servicioCorreo;
        _logger = logger;
        _entorno = entorno;
        _configuracion = configuracion;
        _cotizaciones = cotizaciones;
        _verificacion = verificacion;
    }

    // POST: api/ecommerce/orders
    [HttpPost]
    [EnableRateLimiting("create-order")]
    public Task<ActionResult<RespuestaPedidoDto>> CrearPedido([FromBody] CrearPedidoDto dto,
        [FromHeader(Name = "Idempotency-Key")] string? clave,
        [FromHeader(Name = VerificacionCheckoutService.Cabecera)] string? prueba, CancellationToken ct)
        => CrearPedidoAsync(dto, clave, evidenciaAdjunta: null, prueba, ct);

    [HttpPost("with-evidence")]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("create-order")]
    [RequestSizeLimit(DocumentosPedidoController.MaxBytes + 65_536)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentosPedidoController.MaxBytes, ValueLengthLimit = 32_768)]
    public async Task<ActionResult<RespuestaPedidoDto>> CrearPedidoConComprobante(
        [FromForm] string pedido, IFormFile archivo,
        [FromHeader(Name = "Idempotency-Key")] string? clave,
        [FromHeader(Name = VerificacionCheckoutService.Cabecera)] string? prueba, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(clave)) return BadRequest(new { message = "Falta Idempotency-Key." });
        CrearPedidoDto? dto;
        try { dto = JsonSerializer.Deserialize<CrearPedidoDto>(pedido, JsonSerializerOptions.Web); }
        catch (JsonException) { return BadRequest(new { message = "Los datos del pedido no son válidos." }); }
        if (dto == null) return BadRequest(new { message = "Los datos del pedido son requeridos." });
        if (!TryValidateModel(dto)) return ValidationProblem();
        if (!string.IsNullOrWhiteSpace(dto.ComprobanteBase64))
            return BadRequest(new { message = "Envía el comprobante como archivo adjunto." });
        var bytes = await DocumentosPedidoController.LeerArchivo(archivo, ct);
        if (DocumentosPedidoController.DetectarImagen(bytes) == null)
            return BadRequest(new { message = "Adjunta una imagen JPEG o PNG de hasta 5 MB." });
        return await CrearPedidoAsync(dto, clave, bytes, prueba, ct);
    }

    private async Task<ActionResult<RespuestaPedidoDto>> CrearPedidoAsync(CrearPedidoDto dto, string? clave,
        byte[]? evidenciaAdjunta, string? prueba, CancellationToken ct)
    {
        int? clienteId = int.TryParse(User.FindFirst("customerId")?.Value, out var id) ? id : null;
        if (clienteId == null && string.IsNullOrWhiteSpace(clave))
            return BadRequest(new { message = "Falta Idempotency-Key." });
        if (clave != null && !Guid.TryParseExact(clave, "D", out _))
            return BadRequest(new { message = "Idempotency-Key debe ser un UUID." });
        clave = clave?.ToLowerInvariant();
        var archivo = evidenciaAdjunta == null ? null : Convert.ToHexString(SHA256.HashData(evidenciaAdjunta));
        var huella = clave == null ? null : Convert.ToHexString(SHA256.HashData(clienteId == null
            ? JsonSerializer.SerializeToUtf8Bytes(new { Pedido = dto, Archivo = archivo, Prueba = prueba })
            : archivo == null ? JsonSerializer.SerializeToUtf8Bytes(dto)
            : JsonSerializer.SerializeToUtf8Bytes(new { Pedido = dto, Archivo = archivo })));

        async Task<ActionResult<RespuestaPedidoDto>?> RecuperarPedido()
        {
            if (clave == null) return null;
            var previo = await _context.Pedidos.AsNoTracking().Include(p => p.DetallesPedido)
                .SingleOrDefaultAsync(p => p.ClaveIdempotencia == clave);
            if (previo == null) return null;
            if (previo.ClienteEcommerceId != clienteId || previo.HuellaSolicitud != huella)
                return Conflict(new { message = "La clave ya corresponde a otro pedido." });
            return Ok(MapearPedidoADto(previo));
        }

        if (await RecuperarPedido() is { } existente) return existente;
        using var transaction = await _context.Database.BeginTransactionAsync();

        try
        {
            // Validaciones básicas
            if (string.IsNullOrWhiteSpace(dto.NombreCompletoCliente) ||
                string.IsNullOrWhiteSpace(dto.CorreoCliente) ||
                string.IsNullOrWhiteSpace(dto.TelefonoCliente) ||
                dto.Items == null || !dto.Items.Any() || dto.Items.Any(item => item == null))
            {
                return BadRequest(new { message = "Faltan datos requeridos" });
            }

            var nombreCliente = dto.NombreCompletoCliente.Trim();
            var correoCliente = dto.CorreoCliente.Trim().ToLowerInvariant();
            var telefonoCliente = Regex.Replace(dto.TelefonoCliente, @"\D", "");
            var direccionCliente = dto.DireccionCliente?.Trim() ?? string.Empty;
            var ciudadCliente = dto.CiudadCliente?.Trim() ?? string.Empty;
            var distritoCliente = dto.DistritoCliente?.Trim() ?? string.Empty;
            var referenciaCliente = string.IsNullOrWhiteSpace(dto.ReferenciaCliente) ? null : dto.ReferenciaCliente.Trim();
            var documentoCliente = string.IsNullOrWhiteSpace(dto.NumeroDocumentoCliente)
                ? null
                : Regex.Replace(dto.NumeroDocumentoCliente, @"\D", "");

            if (!NombreRegex.IsMatch(nombreCliente))
                return BadRequest(new { message = "Nombre inválido: solo letras y espacios" });

            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correoCliente))
                return BadRequest(new { message = "Correo inválido" });

            if (clienteId == null && !await _verificacion.ConsumirAsync(correoCliente, prueba, ct))
            {
                await transaction.RollbackAsync(ct);
                if (await RecuperarPedido() is { } recuperado) return recuperado;
                return Conflict(new { code = "guest_verification_required", message = "Verifica tu correo antes de confirmar el pedido." });
            }

            if (!TelefonoRegex.IsMatch(telefonoCliente))
                return BadRequest(new { message = "El teléfono debe tener exactamente 9 dígitos" });

            if (string.IsNullOrWhiteSpace(direccionCliente) || string.IsNullOrWhiteSpace(ciudadCliente) || string.IsNullOrWhiteSpace(distritoCliente))
                return BadRequest(new { message = "Dirección, ciudad y distrito son obligatorios" });

            if (documentoCliente is { Length: > 0 } && documentoCliente.Length is not (8 or 11))
                return BadRequest(new { message = "El documento debe tener 8 u 11 dígitos" });

            var metodoPago = dto.MetodoPago.Trim().ToLowerInvariant();
            if (metodoPago is not ("yape" or "transfer" or "efectivo"))
                return BadRequest(new { message = "Método de pago inválido" });

            if (_entorno?.IsProduction() == true &&
                ((metodoPago == "yape" && string.IsNullOrWhiteSpace(_configuracion?["Checkout:YapeTelefono"])) ||
                 (metodoPago == "transfer" && string.IsNullOrWhiteSpace(_configuracion?["Checkout:TransferenciaCuenta"]))))
                return BadRequest(new { message = "El método de pago no está habilitado." });

            ZonaEnvio? zona = null;
            if (dto.EnvioZonaId.HasValue)
            {
                zona = await _context.ZonasEnvio.AsNoTracking()
                    .SingleOrDefaultAsync(z => z.Id == dto.EnvioZonaId && z.Activa);
                if (zona == null || !dto.TotalCotizado.HasValue)
                    return BadRequest(new { message = "Selecciona una zona de entrega y cotiza el envío." });
                ciudadCliente = zona.Ciudad;
                distritoCliente = zona.Distrito;
            }

            if (zona == null && (_entorno?.IsProduction() == true || await _context.ZonasEnvio.AnyAsync()))
                return BadRequest(new { message = "Selecciona una zona de entrega y cotiza el envío." });

            if (metodoPago == "efectivo" && zona?.Contraentrega != true)
                return BadRequest(new { message = "La zona no admite pago contraentrega." });

            var evidencia = evidenciaAdjunta;
            if (metodoPago == "efectivo" && (evidencia != null || !string.IsNullOrWhiteSpace(dto.ComprobanteBase64)))
                return BadRequest(new { message = "El pago contraentrega no requiere comprobante." });
            if (!string.IsNullOrWhiteSpace(dto.ComprobanteBase64))
            {
                var contenido = dto.ComprobanteBase64;
                if (contenido.StartsWith("data:", StringComparison.Ordinal))
                {
                    var separador = contenido.IndexOf(',');
                    if (separador < 0) return BadRequest(new { message = "Comprobante inválido." });
                    contenido = contenido[(separador + 1)..];
                }
                try { evidencia = Convert.FromBase64String(contenido); }
                catch (FormatException) { return BadRequest(new { message = "Comprobante inválido." }); }
            }
            var imagen = ImagenPrivada.Recodificar(evidencia);
            var tipoEvidencia = imagen?.TipoContenido;
            if (evidencia != null && imagen == null)
                return BadRequest(new { message = "Adjunta un comprobante JPEG o PNG." });

            var tipoComprobante = dto.TipoComprobante.Trim();
            if (tipoComprobante is not ("Boleta" or "Factura"))
                return BadRequest(new { message = "Tipo de comprobante inválido" });

            if (tipoComprobante == "Factura")
            {
                if (string.IsNullOrWhiteSpace(dto.NombreEmpresa) || string.IsNullOrWhiteSpace(dto.RucEmpresa))
                    return BadRequest(new { message = "Para factura, razón social y RUC son obligatorios" });

                var ruc = Regex.Replace(dto.RucEmpresa, @"\D", "");
                if (!RucRegex.IsMatch(ruc))
                    return BadRequest(new { message = "RUC inválido" });
            }

            // Calcular totales
            decimal subtotal = 0;
            evidencia = imagen?.Contenido;
            var detallesPedido = new List<DetallePedido>();

            var productIds = dto.Items.Select(i => i.ProductoId).Distinct().ToList();
            var productos = await _context.Productos
                .Include(p => p.Variantes.Where(v => v.Activo))
                .Where(p => productIds.Contains(p.Id) && p.Activo)
                .ToListAsync();

            foreach (var item in dto.Items)
            {
                var producto = productos.FirstOrDefault(p => p.Id == item.ProductoId);
                if (producto == null)
                    return BadRequest(new { message = $"Producto {item.ProductoId} no encontrado o inactivo" });

                string tallaSnapshot;

                if (!item.VarianteId.HasValue)
                    return BadRequest(new { message = $"Selecciona una talla para {producto.Nombre}" });

                var variante = producto.Variantes.FirstOrDefault(v => v.Id == item.VarianteId.Value);
                if (variante == null)
                    return BadRequest(new { message = $"Talla no encontrada (VariantId {item.VarianteId})" });

                if (variante.Stock < item.Cantidad)
                    return BadRequest(new { message = $"Stock insuficiente para {producto.Nombre} talla {variante.Talla} (disponible: {variante.Stock})" });

                variante.Stock -= item.Cantidad;
                var stockTotal = producto.CalcularStockDeVariantesActivas();
                if (stockTotal > int.MaxValue)
                    return Conflict(new { message = "El stock total excede el límite permitido. Revisa el inventario por talla." });
                producto.Stock = (int)stockTotal;
                variante.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
                tallaSnapshot = variante.Talla;

                producto.FechaActualizacion = DateTimeHelper.GetPeruDateTime();

                var precioUnitario = (producto.PrecioOferta > 0) ? producto.PrecioOferta : producto.Precio;
                var subtotalItem = precioUnitario * item.Cantidad;
                subtotal += subtotalItem;

                detallesPedido.Add(new DetallePedido
                {
                    ProductoId = item.ProductoId,
                    VarianteId = item.VarianteId,
                    CostoUnitarioHistorico = item.VarianteId.HasValue
                        ? producto.Variantes.FirstOrDefault(v => v.Id == item.VarianteId)?.CostoPromedio
                        : producto.CostoPromedio,
                    NombreProducto = producto.Nombre,
                    CodigoProducto = producto.Codigo ?? string.Empty,
                    TallaProducto = tallaSnapshot,
                    MarcaProducto = producto.Marca,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = precioUnitario,
                    Subtotal = subtotalItem
                });
            }

            // Calcular envío
            decimal costoEnvio = zona?.Tarifa ?? (subtotal >= 100 ? 0 : 10);
            decimal total = subtotal + costoEnvio;
            if (zona != null && (dto.TotalCotizado != total ||
                _cotizaciones?.EsValida(dto.CotizacionId, zona.Id, dto.Items, total) != true))
                return Conflict(new { message = "La cotización cambió o venció. Solicita una nueva antes de confirmar." });

            // Generar número de orden
            var numeroPedido = $"ORD-{DateTimeHelper.GetPeruDateTime():yyyyMMdd}-{Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper()}";

            // Crear pedido
            var pedido = new Pedido
            {
                ClienteEcommerceId = clienteId,
                ClaveIdempotencia = clave,
                HuellaSolicitud = huella,
                NumeroPedido = numeroPedido,
                NombreCompletoCliente = nombreCliente,
                CorreoCliente = correoCliente,
                TelefonoCliente = telefonoCliente,
                DireccionCliente = direccionCliente,
                CiudadCliente = ciudadCliente,
                DistritoCliente = distritoCliente,
                ReferenciaCliente = referenciaCliente,
                DocumentoCliente = documentoCliente,
                Subtotal = subtotal,
                CostoEnvio = costoEnvio,
                Total = total,
                MetodoPago = metodoPago,
                DetallePago = dto.DetallesPago,
                EstadoPago = evidencia == null ? Helpers.EstadoPago.Pendiente : "EnRevision",
                EstadoPedido = Helpers.EstadoPedido.Pendiente,
                TipoComprobante = tipoComprobante,
                RazonSocialEmpresa = string.IsNullOrWhiteSpace(dto.NombreEmpresa) ? null : dto.NombreEmpresa.Trim(),
                RucEmpresa = string.IsNullOrWhiteSpace(dto.RucEmpresa) ? null : Regex.Replace(dto.RucEmpresa, @"\D", ""),
                DireccionEmpresa = string.IsNullOrWhiteSpace(dto.DireccionEmpresa) ? null : dto.DireccionEmpresa.Trim(),
                FechaPedido = DateTimeHelper.GetPeruDateTime(),
                FechaCreacion = DateTimeHelper.GetPeruDateTime(),
                FechaActualizacion = DateTimeHelper.GetPeruDateTime(),
                DetallesPedido = detallesPedido
            };

            ReservasPedido.Iniciar(pedido, DateTime.UtcNow);
            if (evidencia != null) ReservasPedido.AmpliarPorComprobante(pedido);
            _context.Pedidos.Add(pedido);
            await _context.SaveChangesAsync();
            ReservasPedido.RegistrarReserva(_context, pedido);
            if (evidencia != null)
            {
                _context.EvidenciasPagoPedido.Add(new EvidenciaPagoPedido
                {
                    PedidoId = pedido.Id,
                    TipoContenido = tipoEvidencia!,
                    Contenido = evidencia,
                    CreadoUtc = DateTime.UtcNow
                });
            }
            NotificacionesPedido.Encolar(_context, pedido, creado: true);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            // Preparar respuesta
            var response = MapearPedidoADto(pedido);

            // Generar boleta simple en archivo .txt (si falla, no interrumpe el pedido)
            try
            {
                BoletaHelper.GenerarBoletaPedido(pedido);
            }
            catch (Exception exBoleta)
            {
                _logger.LogWarning(exBoleta, "No se pudo generar boleta simple para orden {NumeroPedido}", numeroPedido);
            }

            _logger.LogInformation("Orden creada: {NumeroPedido}", numeroPedido);
            return Ok(response);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            if (await RecuperarPedido() is { } previo) return previo;
            _logger.LogWarning("Race condition detectada al crear orden — stock modificado concurrentemente");
            return Conflict(new { message = "El stock de uno o más productos cambió durante el proceso. Por favor intenta de nuevo." });
        }
        catch (DbUpdateException ex) when (clave != null && ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        {
            await transaction.RollbackAsync();
            if (await RecuperarPedido() is { } previo) return previo;
            return Conflict(new { message = "El pedido ya está en curso. Reintenta con la misma clave." });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Error creando orden");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // GET: api/ecommerce/orders/my-orders
    [Authorize]
    [HttpGet("my-orders")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<List<RespuestaPedidoDto>>> GetMisPedidos(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        try
        {
            if (pageSize > 50) pageSize = 50;
            if (pageSize < 1) pageSize = 1;
            if (page < 1) page = 1;

            var clienteIdClaim = User.FindFirst("customerId");
            if (clienteIdClaim == null || !int.TryParse(clienteIdClaim.Value, out var clienteId))
            {
                return Unauthorized(new { message = "No autorizado" });
            }

            var query = _context.Pedidos
                .Include(o => o.DetallesPedido)
                .ThenInclude(od => od.Producto)
                .Where(o => o.ClienteEcommerceId == clienteId)
                .OrderByDescending(o => o.FechaPedido);

            var total = await _context.Pedidos
                .Where(o => o.ClienteEcommerceId == clienteId)
                .CountAsync();

            var pedidos = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var response = pedidos.Select(MapearPedidoADto).ToList();

            return Ok(new
            {
                datos = response,
                pagina = page,
                tamanoPagina = pageSize,
                total,
                totalPaginas = (int)Math.Ceiling((double)total / pageSize)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo órdenes del cliente");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // GET: api/ecommerce/orders/{id}
    [Authorize]
    [HttpGet("{id}")]
    public async Task<ActionResult<RespuestaPedidoDto>> GetPedido(int id)
    {
        try
        {
            var pedido = await _context.Pedidos
                .Include(o => o.DetallesPedido)
                .ThenInclude(od => od.Producto)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (pedido == null)
            {
                return NotFound(new { message = "Orden no encontrada" });
            }

            var clienteIdClaim = User.FindFirst("customerId");
            if (clienteIdClaim == null || !int.TryParse(clienteIdClaim.Value, out var clienteId))
            {
                return Unauthorized(new { message = "No autorizado" });
            }

            if (pedido.ClienteEcommerceId != clienteId)
            {
                return Forbid();
            }

            var response = MapearPedidoADto(pedido);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo orden {PedidoId}", id);
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // GET: api/ecommerce/orders/{id}/receipt
    [Authorize]
    [HttpGet("{id}/receipt")]
    public async Task<IActionResult> GetBoletaPedido(int id, [FromQuery] bool download = false)
    {
        try
        {
            var pedido = await _context.Pedidos
                .Include(o => o.DetallesPedido)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (pedido == null)
                return NotFound(new { message = "Orden no encontrada" });

            var clienteIdClaim = User.FindFirst("customerId");
            if (clienteIdClaim == null || !int.TryParse(clienteIdClaim.Value, out var clienteId))
                return Unauthorized(new { message = "No autorizado" });

            if (pedido.ClienteEcommerceId != clienteId)
                return Forbid();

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
            _logger.LogError(ex, "Error obteniendo boleta de pedido {PedidoId}", id);
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    private RespuestaPedidoDto MapearPedidoADto(Pedido pedido)
    {
        return new RespuestaPedidoDto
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
    }
}
