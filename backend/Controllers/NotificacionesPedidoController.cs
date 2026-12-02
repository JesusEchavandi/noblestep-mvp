using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController, Authorize(Roles = "Administrador")]
[Route("api/admin/order-notifications")]
public sealed class NotificacionesPedidoController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct) => Ok(await db.NotificacionesPedido.AsNoTracking()
        .Where(n => n.EnviadaUtc == null).OrderByDescending(n => n.AgotadaUtc != null).ThenBy(n => n.Id)
        .Take(100).Select(n => new { n.Id, n.PedidoId, n.NumeroPedido, n.Tipo, n.EstadoPedido, n.Intentos,
            n.AgotadaUtc, n.DisponibleUtc, n.LeaseExpiraUtc }).ToListAsync(ct));

    [HttpPost("{id:long}/retry")]
    public async Task<IActionResult> Reintentar(long id, CancellationToken ct)
    {
        var notification = await db.NotificacionesPedido.SingleOrDefaultAsync(n => n.Id == id, ct);
        if (notification == null) return NotFound();
        if (notification.EnviadaUtc != null || notification.AgotadaUtc == null || notification.LeaseExpiraUtc > DateTime.UtcNow)
            return Conflict(new { message = "Solo pueden reintentarse avisos agotados sin envío activo." });
        notification.Intentos = 0;
        notification.AgotadaUtc = null;
        notification.DisponibleUtc = DateTime.UtcNow;
        notification.LeaseId = null;
        notification.LeaseExpiraUtc = null;
        AuditoriaOperacion.Agregar(db, User, "ReintentarNotificacion", "Pedido", notification.PedidoId, $"Aviso {id} reprogramado.");
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
