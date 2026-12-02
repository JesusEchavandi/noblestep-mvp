using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/checkout/guest-verification")]
[EnableRateLimiting("verify-guest-checkout")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VerificacionCheckoutController(VerificacionCheckoutService verificacion, ServicioCorreo correo,
    ILogger<VerificacionCheckoutController> logger) : ControllerBase
{
    [HttpPost("request")]
    public async Task<IActionResult> Solicitar(Solicitud dto, CancellationToken ct)
    {
        var direccion = dto.Correo.Trim().ToLowerInvariant();
        var codigo = await verificacion.EmitirAsync(direccion, ct);
        if (codigo == null)
            return StatusCode(429, new { message = "Espera antes de solicitar otro código para este correo." });
        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(10));
            await correo.EnviarCodigoCheckoutAsync(direccion, codigo, limite.Token);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo enviar un código de checkout.");
            return StatusCode(503, new { message = "No se pudo enviar el código. Inténtalo de nuevo más tarde." });
        }
        return Accepted(new { message = "Enviamos un código válido durante 10 minutos." });
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirmar(Confirmacion dto, CancellationToken ct)
    {
        var prueba = await verificacion.VerificarAsync(dto.Correo.Trim().ToLowerInvariant(), dto.Codigo, ct);
        return prueba == null ? BadRequest(new { message = "El código es inválido o venció. Solicita otro si es necesario." })
            : Ok(new { prueba });
    }

    public sealed record Solicitud([Required, EmailAddress, MaxLength(120)] string Correo);
    public sealed record Confirmacion([Required, EmailAddress, MaxLength(120)] string Correo,
        [Required, RegularExpression("^[0-9]{6}$")] string Codigo);
}
