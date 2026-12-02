using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;

namespace NobleStep.Api.Services;

public sealed class NotificacionesPedidoWorker(
    IServiceScopeFactory scopes, IConfiguration config, ILogger<NotificacionesPedidoWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("Pedidos:EnviarNotificaciones", true)) return;
        while (!ct.IsCancellationRequested)
        {
            try { if (await ProcesarUnaAsync(ct)) continue; }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            { logger.LogError("No se pudo procesar la cola de pedidos ({Tipo}).", ex.GetType().Name); }
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }

    public async Task<bool> ProcesarUnaAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var lease = Guid.NewGuid().ToString("D");
        var available = db.NotificacionesPedido.Where(n => n.EnviadaUtc == null && n.AgotadaUtc == null &&
            n.DisponibleUtc <= now && (n.LeaseExpiraUtc == null || n.LeaseExpiraUtc <= now));
        var id = await available.OrderBy(n => n.DisponibleUtc).ThenBy(n => n.Id)
            .Select(n => (long?)n.Id).FirstOrDefaultAsync(ct);
        if (!id.HasValue) return false;
        var acquired = await available.Where(n => n.Id == id).ExecuteUpdateAsync(set => set
            .SetProperty(n => n.LeaseId, lease).SetProperty(n => n.LeaseExpiraUtc, now.AddMinutes(2)), ct);
        if (acquired == 0) return true;
        var current = db.NotificacionesPedido.Where(n => n.Id == id && n.LeaseId == lease);
        var notification = await current.AsNoTracking().SingleAsync(ct);
        try
        {
            var mail = scope.ServiceProvider.GetRequiredService<IServicioCorreo>();
            var task = notification.Tipo == "Creado"
                ? mail.EnviarCorreoConfirmacionPedidoAsync(notification.Correo, notification.NumeroPedido,
                    notification.Nombre, notification.Total,
                    JsonSerializer.Deserialize<List<RespuestaDetallePedidoDto>>(notification.ItemsJson) ?? [])
                : mail.EnviarCorreoActualizacionEstadoPedidoAsync(notification.Correo, notification.NumeroPedido,
                    notification.Nombre, notification.EstadoPedido);
            await task.WaitAsync(TimeSpan.FromSeconds(30), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var attempts = notification.Intentos + 1;
            now = DateTime.UtcNow;
            DateTime? exhausted = attempts >= 6 ? now : null;
            await current.ExecuteUpdateAsync(set => set.SetProperty(n => n.Intentos, attempts)
                .SetProperty(n => n.DisponibleUtc, now.AddMinutes(Math.Pow(2, attempts)))
                .SetProperty(n => n.AgotadaUtc, exhausted)
                .SetProperty(n => n.LeaseId, (string?)null).SetProperty(n => n.LeaseExpiraUtc, (DateTime?)null), ct);
            logger.LogWarning("Notificación {Id}, intento {Intento}, error {Tipo}.", id, attempts, ex.GetType().Name);
            return true;
        }
        await current.ExecuteUpdateAsync(set => set.SetProperty(n => n.EnviadaUtc, DateTime.UtcNow)
            .SetProperty(n => n.LeaseId, (string?)null).SetProperty(n => n.LeaseExpiraUtc, (DateTime?)null), ct);
        return true;
    }
}
