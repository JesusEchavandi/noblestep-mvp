using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Helpers;

namespace NobleStep.Api.Services;

public sealed class VencimientoReservasWorker(
    IServiceScopeFactory scopes, IConfiguration configuracion, ILogger<VencimientoReservasWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuracion.GetValue("Inventario:VencerReservas", true)) return;
        using var reloj = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await reloj.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var ahora = DateTime.UtcNow;
                var ids = await db.Pedidos.AsNoTracking()
                    .Where(p => p.EstadoReserva == ReservasPedido.Activa && p.ReservaHastaUtc <= ahora &&
                        p.EstadoPago != EstadoPago.Pagado)
                    .OrderBy(p => p.ReservaHastaUtc).Select(p => p.Id).Take(100).ToListAsync(ct);
                foreach (var id in ids)
                {
                    try
                    {
                        var pedido = await db.Pedidos.FindAsync([id], ct);
                        if (pedido != null && ReservasPedido.EsVencida(pedido))
                        {
                            await ReservasPedido.CambiarEstadoAsync(db, pedido, EstadoPedido.Vencido, null, ct: ct);
                            NotificacionesPedido.Encolar(db, pedido);
                            AuditoriaOperacion.Agregar(db, null, "VencerReserva", "Pedido", pedido.Id, "Reserva vencida automáticamente.");
                            await db.SaveChangesAsync(ct);
                        }
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        logger.LogDebug("La reserva {PedidoId} fue modificada por otra operación", id);
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        logger.LogError(ex, "No se pudo vencer la reserva {PedidoId}", id);
                    }
                    finally
                    {
                        db.ChangeTracker.Clear();
                    }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "No se pudieron consultar las reservas pendientes de vencimiento");
            }
        }
    }
}
