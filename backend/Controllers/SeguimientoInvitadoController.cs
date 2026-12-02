using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/ecommerce/guest-orders")]
[EnableRateLimiting("guest-access")]
public sealed class SeguimientoInvitadoController(
    AppDbContext db, ServicioCorreo correo, AccesoPedidoInvitado acceso, ILogger<SeguimientoInvitadoController> logger) : ControllerBase
{
    [HttpPost("request")]
    public async Task<IActionResult> Solicitar(Solicitud dto, CancellationToken ct)
    {
        var numero = dto.NumeroPedido.Trim().ToUpperInvariant();
        var email = dto.Correo.Trim().ToLowerInvariant();
        var pedidoId = await db.Pedidos
            .Where(p => p.NumeroPedido == numero && p.CorreoCliente == email && p.ClienteEcommerceId == null)
            .Select(p => (int?)p.Id).SingleOrDefaultAsync(ct);
        if (pedidoId.HasValue)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var hash = Hash(token);
            var vence = DateTime.UtcNow.AddMinutes(15);
            await db.Pedidos.Where(p => p.Id == pedidoId.Value).ExecuteUpdateAsync(q => q
                .SetProperty(p => p.InvitadoTokenHash, hash)
                .SetProperty(p => p.InvitadoTokenVenceUtc, vence), ct);
            try { await correo.EnviarSeguimientoInvitadoAsync(email, token, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("No se pudo enviar el enlace de seguimiento del pedido {Id}.", pedidoId);
            }
        }
        return Accepted(new { message = "Si los datos corresponden a un pedido como invitado, recibirás un enlace." });
    }

    [HttpPost("redeem")]
    public async Task<IActionResult> Canjear(Canje dto, CancellationToken ct)
    {
        var hash = Hash(dto.Token);
        var ahora = DateTime.UtcNow;
        var consulta = db.Pedidos.Where(p => p.ClienteEcommerceId == null &&
            p.InvitadoTokenHash == hash && p.InvitadoTokenVenceUtc > ahora);
        var pedido = await consulta.AsNoTracking().SingleOrDefaultAsync(ct);
        if (pedido == null || await consulta.ExecuteUpdateAsync(q => q
            .SetProperty(p => p.InvitadoTokenHash, (string?)null)
            .SetProperty(p => p.InvitadoTokenVenceUtc, (DateTime?)null), ct) != 1)
            return NotFound(new { message = "El enlace ya no está disponible. Solicita otro." });
        Response.Headers.CacheControl = "no-store";
        return Ok(new
        {
            pedido.NumeroPedido, pedido.FechaPedido, pedido.EstadoPedido, pedido.EstadoPago, pedido.Total,
            pedidoId = pedido.Id, permiteComprobante = ReservasPedido.PermiteComprobante(pedido),
            acceso = acceso.Crear(pedido.Id)
        });
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));

    [HttpGet("{pedidoId:int}/status")]
    [Authorize(AuthenticationSchemes = AccesoPedidoInvitado.Esquema)]
    [EnableRateLimiting("catalog")]
    public async Task<IActionResult> ConsultarEstado(int pedidoId, CancellationToken ct)
    {
        if (User.FindFirst(AccesoPedidoInvitado.ClaimPedido)?.Value != pedidoId.ToString(System.Globalization.CultureInfo.InvariantCulture))
            return NotFound();
        var pedido = await db.Pedidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == pedidoId && p.ClienteEcommerceId == null, ct);
        if (pedido == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return Ok(new
        {
            pedido.NumeroPedido, pedido.EstadoPedido, pedido.EstadoPago, pedido.Total,
            permiteComprobante = ReservasPedido.PermiteComprobante(pedido)
        });
    }

    public sealed record Solicitud([Required, MaxLength(50)] string NumeroPedido,
        [Required, EmailAddress, MaxLength(254)] string Correo);
    public sealed record Canje([Required, RegularExpression("^[A-F0-9]{64}$")] string Token);
}
