using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

public sealed class NotificacionesAtencionWorker(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<NotificacionesAtencionWorker> logger) : BackgroundService
{
    private const int MaxIntentos = 6;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue<bool>("Atencion:EnviarNotificaciones"))
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await ProcesarUnaAsync(stoppingToken))
                    continue;
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("No se pudo procesar la cola de atención ({ErrorType}).", error.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task<bool> ProcesarUnaAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ahora = DateTime.UtcNow;
        var leaseId = Guid.NewGuid().ToString();
        var cola = db.Set<NotificacionAtencion>();
        var elegibles = cola.Where(n => n.EnviadaUtc == null && n.AgotadaUtc == null &&
            n.DisponibleUtc <= ahora && (n.LeaseExpiraUtc == null || n.LeaseExpiraUtc <= ahora));
        var id = await elegibles.OrderBy(n => n.DisponibleUtc).ThenBy(n => n.Id)
            .Select(n => (long?)n.Id).FirstOrDefaultAsync(cancellationToken);
        if (id == null)
            return false;

        var adquiridas = await elegibles.Where(n => n.Id == id).ExecuteUpdateAsync(set => set
            .SetProperty(n => n.LeaseId, leaseId)
            .SetProperty(n => n.LeaseExpiraUtc, ahora.AddMinutes(2)), cancellationToken);
        if (adquiridas == 0)
            return true;

        var actual = cola.Where(n => n.Id == id && n.LeaseId == leaseId);
        var envio = await actual.AsNoTracking().SingleAsync(cancellationToken);
        var solicitud = await db.Set<SolicitudAtencion>().AsNoTracking()
            .SingleAsync(s => s.Id == envio.SolicitudId, cancellationToken);
        var correo = scope.ServiceProvider.GetRequiredService<ServicioCorreo>();

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            await correo.EnviarNotificacionAtencionAsync(solicitud.Correo, solicitud.Id,
                envio.Tipo == "Respuesta" ? solicitud.Respuesta : null, timeout.Token);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            var intentos = envio.Intentos + 1;
            var falloUtc = DateTime.UtcNow;
            DateTime? agotadaUtc = intentos >= MaxIntentos ? falloUtc : null;
            await actual.ExecuteUpdateAsync(set => set
                .SetProperty(n => n.Intentos, intentos)
                .SetProperty(n => n.DisponibleUtc, falloUtc.AddMinutes(Math.Pow(2, intentos)))
                .SetProperty(n => n.AgotadaUtc, agotadaUtc)
                .SetProperty(n => n.LeaseId, (string?)null)
                .SetProperty(n => n.LeaseExpiraUtc, (DateTime?)null), cancellationToken);
            logger.LogWarning("Falló la notificación {NotificacionId} en intento {Intento} ({ErrorType}).",
                id, intentos, error.GetType().Name);
            return true;
        }

        await actual.ExecuteUpdateAsync(set => set
            .SetProperty(n => n.EnviadaUtc, DateTime.UtcNow)
            .SetProperty(n => n.LeaseId, (string?)null)
            .SetProperty(n => n.LeaseExpiraUtc, (DateTime?)null), cancellationToken);
        return true;
    }
}
