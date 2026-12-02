using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NobleStep.Application.Inventory;
namespace NobleStep.Api.Controllers;

[ApiController, Authorize(Roles = "Administrador")]
[Route("api/inventory/adjustments")]
public sealed class AjustesInventarioController(AdjustInventory useCase) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Adjust(AdjustmentBody body, [FromHeader(Name = "Idempotency-Key")] string key, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        var result = await useCase.ExecuteAsync(new(body.ProductoId, body.VarianteId, body.ExistenciaFisica,
            body.DisponibleEsperado, body.Motivo, userId, key), ct);
        return result.Code switch {
            "ok" => Ok(new { stockAnterior = result.OldAvailable, stockDisponible = result.NewAvailable, stockReservado = result.Reserved }),
            "not_found" => NotFound(), "invalid_input" => BadRequest(new { code = result.Code }),
            _ => Conflict(new { code = result.Code, message = "El inventario cambió o el conteo no cubre las reservas. Actualiza y revisa el ajuste." })
        };
    }
    public sealed record AdjustmentBody(int ProductoId, int VarianteId, [Range(0,10000)] int ExistenciaFisica,
        [Range(0,10000)] int DisponibleEsperado, [Required, MaxLength(160)] string Motivo);
}
