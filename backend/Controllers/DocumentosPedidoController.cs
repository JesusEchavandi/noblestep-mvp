using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ecommerce/orders/{pedidoId:int}")]
public sealed class DocumentosPedidoController(AppDbContext db) : ControllerBase
{
    internal const int MaxBytes = 5 * 1024 * 1024;
    private const string EsquemasComprobantes = "Bearer," + AccesoPedidoInvitado.Esquema;

    [HttpPost("payment-evidence")]
    [Authorize(AuthenticationSchemes = EsquemasComprobantes)]
    [RequestSizeLimit(MaxBytes + 65_536)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxBytes)]
    public async Task<IActionResult> AdjuntarEvidencia(int pedidoId, IFormFile archivo, CancellationToken ct)
    {
        var pedido = await BuscarPedidoAutorizado(pedidoId, ct, admitirInvitado: true);
        if (pedido == null) return NotFound();
        if (!ReservasPedido.PermiteComprobante(pedido))
            return Conflict(new { message = "El pedido no admite un nuevo comprobante." });

        var bytes = await LeerArchivo(archivo, ct);
        var imagen = ImagenPrivada.Recodificar(bytes);
        if (imagen == null) return BadRequest(new { message = "Adjunta una imagen JPEG o PNG de hasta 5 MB." });
        var evidencia = new EvidenciaPagoPedido
        {
            PedidoId = pedidoId, TipoContenido = imagen.TipoContenido, Contenido = imagen.Contenido,
            Estado = "EnRevision", CreadoUtc = DateTime.UtcNow
        };
        db.EvidenciasPagoPedido.Add(evidencia);
        pedido.EstadoPago = "EnRevision";
        ReservasPedido.AmpliarPorComprobante(pedido);
        pedido.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
        AuditoriaOperacion.Agregar(db, User, "AdjuntarComprobante", "Pedido", pedido.Id, "Comprobante presentado para revisión.");
        if (!await Guardar(ct)) return Conflict(new { message = "El pedido cambió. Actualízalo e inténtalo de nuevo." });
        return Ok(new { evidencia.Id, evidencia.Estado });
    }

    [HttpGet("payment-evidence")]
    [Authorize(AuthenticationSchemes = EsquemasComprobantes)]
    public async Task<IActionResult> ListarEvidencias(int pedidoId, CancellationToken ct)
    {
        if (await BuscarPedidoAutorizado(pedidoId, ct, admitirInvitado: true) == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        var items = await db.EvidenciasPagoPedido.Where(x => x.PedidoId == pedidoId).OrderByDescending(x => x.Id)
            .Select(x => new { x.Id, x.Estado, x.Motivo, x.CreadoUtc }).ToListAsync(ct);
        return Ok(items);
    }

    [HttpGet("payment-evidence/{id:int}")]
    public async Task<IActionResult> DescargarEvidencia(int pedidoId, int id, CancellationToken ct)
    {
        if (await BuscarPedidoAutorizado(pedidoId, ct) == null) return NotFound();
        var archivo = await db.EvidenciasPagoPedido.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.PedidoId == pedidoId, ct);
        if (archivo == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return File(archivo.Contenido, "application/octet-stream",
            archivo.TipoContenido == "image/png" ? "comprobante.png" : "comprobante.jpg");
    }

    [HttpGet("fiscal-documents")]
    public async Task<IActionResult> ListarDocumentos(int pedidoId, CancellationToken ct)
    {
        if (await BuscarPedidoAutorizado(pedidoId, ct) == null) return NotFound();
        var items = await db.DocumentosFiscalesPedido.Where(x => x.PedidoId == pedidoId)
            .Select(x => new { x.Id, x.Tipo, x.Serie, x.Numero, x.FechaEmision }).ToListAsync(ct);
        return Ok(items);
    }

    [HttpGet("fiscal-documents/{id:int}")]
    public async Task<IActionResult> DescargarDocumento(int pedidoId, int id, CancellationToken ct)
    {
        if (await BuscarPedidoAutorizado(pedidoId, ct) == null) return NotFound();
        var archivo = await db.DocumentosFiscalesPedido.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.PedidoId == pedidoId, ct);
        if (archivo == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return File(archivo.Contenido, "application/octet-stream", $"{archivo.Serie}-{archivo.Numero}.pdf");
    }

    [HttpPost("fiscal-documents")]
    [Authorize(Roles = "Administrador")]
    [RequestSizeLimit(MaxBytes + 65_536)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxBytes)]
    public async Task<IActionResult> RegistrarDocumento(int pedidoId, [FromForm] DatosDocumento dto, CancellationToken ct)
    {
        var pedido = await db.Pedidos.FindAsync([pedidoId], ct);
        if (pedido == null) return NotFound();
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
            return Unauthorized();
        if (dto.Tipo != pedido.TipoComprobante || dto.FechaEmision == default ||
            dto.FechaEmision > DateOnly.FromDateTime(DateTimeHelper.GetPeruDateTime()))
            return BadRequest(new { message = "El tipo debe coincidir con el pedido y la fecha debe ser válida." });
        var bytes = await LeerArchivo(dto.Archivo, ct);
        if (bytes == null || !bytes.AsSpan().StartsWith("%PDF-"u8))
            return BadRequest(new { message = "Adjunta un PDF de hasta 5 MB." });
        var documento = new DocumentoFiscalPedido
        {
            PedidoId = pedidoId, Tipo = dto.Tipo, Serie = dto.Serie.ToUpperInvariant(),
            Numero = dto.Numero.TrimStart('0'), FechaEmision = dto.FechaEmision,
            UsuarioId = usuarioId, Contenido = bytes
        };
        if (documento.Numero.Length == 0) return BadRequest(new { message = "El número debe ser mayor que cero." });
        db.DocumentosFiscalesPedido.Add(documento);
        if (!await Guardar(ct)) return Conflict(new { message = "El documento ya existe o el pedido cambió." });
        return Ok(new { documento.Id });
    }

    private Task<Pedido?> BuscarPedidoAutorizado(int id, CancellationToken ct, bool admitirInvitado = false)
    {
        if (User.IsInRole("Administrador")) return db.Pedidos.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (admitirInvitado && int.TryParse(User.FindFirstValue(AccesoPedidoInvitado.ClaimPedido), out var pedidoInvitado) && pedidoInvitado == id)
            return db.Pedidos.SingleOrDefaultAsync(p => p.Id == id && p.ClienteEcommerceId == null, ct);
        if (!int.TryParse(User.FindFirstValue("customerId"), out var clienteId)) return Task.FromResult<Pedido?>(null);
        return db.Pedidos.SingleOrDefaultAsync(p => p.Id == id && p.ClienteEcommerceId == clienteId, ct);
    }

    internal static async Task<byte[]?> LeerArchivo(IFormFile? archivo, CancellationToken ct)
    {
        if (archivo == null || archivo.Length is <= 0 or > MaxBytes) return null;
        using var buffer = new MemoryStream((int)archivo.Length);
        await archivo.CopyToAsync(buffer, ct);
        return buffer.Length <= MaxBytes ? buffer.ToArray() : null;
    }

    internal static string? DetectarImagen(byte[]? contenido) => ImagenPrivada.Recodificar(contenido)?.TipoContenido;

    private async Task<bool> Guardar(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateException) { return false; }
    }

    public sealed class DatosDocumento
    {
        [RegularExpression("^(Boleta|Factura)$"), Required] public string Tipo { get; set; } = "";
        [RegularExpression("^[A-Za-z0-9]{1,10}$"), Required] public string Serie { get; set; } = "";
        [RegularExpression("^[0-9]{1,15}$"), Required] public string Numero { get; set; } = "";
        public DateOnly FechaEmision { get; set; }
        [Required] public IFormFile Archivo { get; set; } = null!;
    }
}
