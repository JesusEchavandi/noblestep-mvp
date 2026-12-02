using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Application.Operations;
namespace NobleStep.Infrastructure.Operations;
public sealed class EfOperationHealth(AppDbContext db) : IOperationHealth
{
    public async Task<OperationHealth> ReadAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var cutoff = now.AddHours(-48);
        var expired = await db.Pedidos.CountAsync(p => p.EstadoReserva == "Activa" && p.ReservaHastaUtc <= now && p.EstadoPago != "Pagado", ct);
        var orderQueue = db.NotificacionesPedido.Where(n => n.EnviadaUtc == null);
        var identityQueue = db.SesionesCorreo.Where(n => n.EnviadaUtc == null);
        var orderPending = await orderQueue.CountAsync(n => n.AgotadaUtc == null, ct);
        var orderExhausted = await orderQueue.CountAsync(n => n.AgotadaUtc != null, ct);
        var identityPending = await identityQueue.CountAsync(n => n.AgotadaUtc == null, ct);
        var identityExhausted = await identityQueue.CountAsync(n => n.AgotadaUtc != null, ct);
        var latePaid = await db.Pedidos.CountAsync(p => p.EstadoPago == "Pagado" &&
            (p.EstadoPedido == "Pendiente" || p.EstadoPedido == "Confirmado") &&
            db.MovimientosPagoPedido.Any(m => m.PedidoId == p.Id && m.Tipo == "Cobro" && m.CreadoUtc <= cutoff), ct);
        var oldest = await orderQueue.Where(n => n.AgotadaUtc == null).MinAsync(n => (DateTime?)n.CreadaUtc, ct);
        return new(now, expired, orderPending, orderExhausted, identityPending, identityExhausted, latePaid, oldest);
    }
}
