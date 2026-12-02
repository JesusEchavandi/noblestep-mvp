using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Authorize(Roles = "Administrador")]
[Route("api/admin/ecommerce-orders/{pedidoId:int}/payments")]
public sealed class PagosPedidoController(AppDbContext db) : ControllerBase
{
    [HttpPost("verify")]
    public async Task<IActionResult> Verificar(int pedidoId, ConfirmacionPago dto, CancellationToken ct)
    {
        var pedido = await db.Pedidos.FindAsync([pedidoId], ct);
        if (pedido == null) return NotFound();
        if (!TryUsuario(out var usuarioId)) return Unauthorized();
        if (ReservasPedido.EsVencida(pedido))
            return Conflict(new { message = "La reserva del pedido venció." });
        if (pedido.Total != dto.Importe)
            return Conflict(new { message = "El importe debe coincidir con el total del pedido." });

        if (pedido.MetodoPago == "efectivo")
        {
            if (pedido.EstadoPedido != EstadoPedido.Enviado || pedido.EstadoPago != EstadoPago.Pendiente)
                return Conflict(new { message = "El cobro contraentrega requiere un pedido despachado y pendiente de pago." });
            pedido.EstadoPedido = EstadoPedido.Entregado;
            pedido.FechaEntregado = DateTimeHelper.GetPeruDateTime();
        }
        else
        {
            if (pedido.EstadoPago != "EnRevision" || pedido.EstadoPedido is "Cancelado" or "Vencido" or "Devuelto")
                return Conflict(new { message = "El pedido no tiene un comprobante en revisión." });
            var evidencia = await db.EvidenciasPagoPedido.OrderByDescending(x => x.Id)
                .FirstOrDefaultAsync(x => x.PedidoId == pedidoId && x.Estado == "EnRevision", ct);
            if (evidencia == null) return Conflict(new { message = "El comprobante ya no está en revisión." });
            evidencia.Estado = "Verificado";
        }

        pedido.EstadoPago = EstadoPago.Pagado;
        return await RegistrarMovimiento(pedido, dto, usuarioId, "Cobro", ct);
    }

    [HttpPost("reject")]
    public async Task<IActionResult> Rechazar(int pedidoId, RechazoPago dto, CancellationToken ct)
    {
        var pedido = await db.Pedidos.FindAsync([pedidoId], ct);
        if (pedido == null) return NotFound();
        if (pedido.EstadoPago != "EnRevision") return Conflict();
        var evidencia = await db.EvidenciasPagoPedido.OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(x => x.PedidoId == pedidoId && x.Estado == "EnRevision", ct);
        if (evidencia == null) return Conflict();
        evidencia.Estado = "Rechazado";
        evidencia.Motivo = dto.Motivo.Trim();
        pedido.EstadoPago = "Rechazado";
        pedido.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
        AuditoriaOperacion.Agregar(db, User, "RechazarPago", "Pedido", pedido.Id, "Comprobante rechazado.");
        return await Guardar(ct);
    }

    [HttpPost("refund")]
    public IActionResult RegistrarReembolso(int pedidoId, ConfirmacionPago dto, CancellationToken ct)
        => BadRequest(new { code = "refund_evidence_required", message = "El reembolso requiere referencia, importe y una imagen del comprobante mediante refund-with-evidence." });

    [HttpPost("refund-with-evidence")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImagenPrivada.MaxBytes + 65_536)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImagenPrivada.MaxBytes)]
    public async Task<IActionResult> RegistrarReembolsoConEvidencia(int pedidoId, [FromForm] DatosReembolso dto, CancellationToken ct)
    {
        var pedido = await db.Pedidos.FindAsync([pedidoId], ct);
        if (pedido == null) return NotFound();
        if (!TryUsuario(out var usuarioId)) return Unauthorized();
        if (pedido.EstadoPedido is not ("Cancelado" or "Devuelto") ||
            pedido.EstadoPago is not ("Pagado" or "ReembolsoPendiente") || dto.Importe != pedido.Total ||
            !await db.MovimientosPagoPedido.AnyAsync(x => x.PedidoId == pedidoId && x.Tipo == "Cobro", ct))
            return Conflict(new { message = "Se requiere un cobro conciliado por el monto total y un pedido cancelado o devuelto." });
        var bytes = await DocumentosPedidoController.LeerArchivo(dto.Archivo, ct);
        var imagen = ImagenPrivada.Recodificar(bytes);
        if (imagen == null) return BadRequest(new { message = "Adjunta evidencia del reembolso en JPEG o PNG válido de hasta 5 MB." });
        pedido.EstadoPago = EstadoPago.Reembolsado;
        return await RegistrarMovimiento(pedido, new(dto.Referencia, dto.Importe), usuarioId, "Reembolso", ct, imagen);
    }

    [HttpGet("refund/evidence")]
    public async Task<IActionResult> DescargarEvidenciaReembolso(int pedidoId, CancellationToken ct)
    {
        var movimiento = await db.MovimientosPagoPedido.AsNoTracking()
            .SingleOrDefaultAsync(x => x.PedidoId == pedidoId && x.Tipo == "Reembolso", ct);
        if (movimiento?.EvidenciaContenido == null) return NotFound();
        AuditoriaOperacion.Agregar(db, User, "ConsultarEvidenciaReembolso", "Pedido", pedidoId, "Consulta administrativa del comprobante de reembolso.");
        await db.SaveChangesAsync(ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(movimiento.EvidenciaContenido, "application/octet-stream",
            movimiento.EvidenciaTipoContenido == "image/png" ? "reembolso.png" : "reembolso.jpg");
    }

    private bool TryUsuario(out int id) => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out id);

    private async Task<IActionResult> RegistrarMovimiento(
        Pedido pedido, ConfirmacionPago dto, int usuarioId, string tipo, CancellationToken ct, ImagenRecodificada? evidencia = null)
    {
        var referencia = dto.Referencia.Trim().ToUpperInvariant();
        if (referencia.Length == 0) return BadRequest();
        pedido.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
        db.MovimientosPagoPedido.Add(new MovimientoPagoPedido
        {
            PedidoId = pedido.Id, Tipo = tipo, Metodo = pedido.MetodoPago,
            Importe = dto.Importe, Referencia = referencia, UsuarioId = usuarioId, CreadoUtc = DateTime.UtcNow,
            EvidenciaContenido = evidencia?.Contenido, EvidenciaTipoContenido = evidencia?.TipoContenido,
            EvidenciaSha256 = evidencia == null ? null : Convert.ToHexString(SHA256.HashData(evidencia.Contenido))
        });
        AuditoriaOperacion.Agregar(db, User, tipo, "Pedido", pedido.Id, "Movimiento de pago registrado.");
        return await Guardar(ct);
    }

    private async Task<IActionResult> Guardar(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "El pedido cambió o la referencia ya se registró." });
        }
        return NoContent();
    }

    public sealed record ConfirmacionPago([Required, MaxLength(100)] string Referencia,
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Importe);
    public sealed record RechazoPago([Required, MaxLength(300)] string Motivo);
    public sealed class DatosReembolso
    {
        [Required, MaxLength(100)] public string Referencia { get; set; } = "";
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] public decimal Importe { get; set; }
        [Required] public IFormFile Archivo { get; set; } = null!;
    }
}
