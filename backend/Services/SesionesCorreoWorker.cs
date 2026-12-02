using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;

namespace NobleStep.Api.Services;

public sealed class SesionesCorreoWorker(IServiceScopeFactory scopes, IConfiguration config,
    ILogger<SesionesCorreoWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("Sesiones:EnviarNotificaciones", true)) return;
        while (!ct.IsCancellationRequested)
        {
            try { if (await ProcesarUnaAsync(ct)) continue; }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            { logger.LogError("No se pudo procesar correo de identidad ({Tipo}).", ex.GetType().Name); }
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }

    public async Task<bool> ProcesarUnaAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var lease = Guid.NewGuid().ToString();
        var available = db.SesionesCorreo.Where(n => n.EnviadaUtc == null && n.AgotadaUtc == null &&
            n.DisponibleUtc <= now && (n.LeaseExpiraUtc == null || n.LeaseExpiraUtc <= now));
        var id = await available.OrderBy(n => n.DisponibleUtc).ThenBy(n => n.Id).Select(n => (long?)n.Id).FirstOrDefaultAsync(ct);
        if (!id.HasValue) return false;
        var acquired = await available.Where(n => n.Id == id).ExecuteUpdateAsync(set => set
            .SetProperty(n => n.LeaseId, lease).SetProperty(n => n.LeaseExpiraUtc, now.AddMinutes(2)), ct);
        if (acquired == 0) return true;
        var current = db.SesionesCorreo.Where(n => n.Id == id && n.LeaseId == lease);
        var notification = await current.AsNoTracking().SingleAsync(ct);
        if (notification.Tipo == "Recuperacion" && (!notification.VenceUtc.HasValue || notification.VenceUtc <= now ||
            !await db.ClientesEcommerce.AnyAsync(c => c.Id == notification.ClienteId && c.Activo &&
                c.TokenRecuperacion == notification.TokenHash && c.ExpiracionRecuperacion > now, ct)))
        {
            await current.ExecuteUpdateAsync(set => set.SetProperty(n => n.AgotadaUtc, now)
                .SetProperty(n => n.TokenProtegido, (string?)null).SetProperty(n => n.LeaseId, (string?)null)
                .SetProperty(n => n.LeaseExpiraUtc, (DateTime?)null), ct);
            return true;
        }
        try
        {
            var mail = scope.ServiceProvider.GetRequiredService<IServicioCorreo>();
            Task task;
            if (notification.Tipo == "Recuperacion")
            {
                var protection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                var token = protection.CreateProtector(SesionesCorreo.Proposito).Unprotect(notification.TokenProtegido!);
                task = mail.EnviarCorreoRestablecimientoAsync(notification.Correo, token, notification.Nombre);
            }
            else if (notification.Tipo == "Bienvenida") task = mail.EnviarCorreoBienvenidaAsync(notification.Correo, notification.Nombre);
            else throw new InvalidOperationException("Tipo de correo desconocido.");
            await task.WaitAsync(TimeSpan.FromSeconds(30), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var attempts = notification.Intentos + 1;
            now = DateTime.UtcNow;
            DateTime? exhausted = attempts >= 6 || notification.VenceUtc <= now ? now : null;
            await current.ExecuteUpdateAsync(set => set.SetProperty(n => n.Intentos, attempts)
                .SetProperty(n => n.DisponibleUtc, now.AddSeconds(5 * Math.Pow(2, attempts)))
                .SetProperty(n => n.AgotadaUtc, exhausted)
                .SetProperty(n => n.TokenProtegido, exhausted.HasValue ? null : notification.TokenProtegido)
                .SetProperty(n => n.LeaseId, (string?)null).SetProperty(n => n.LeaseExpiraUtc, (DateTime?)null), ct);
            logger.LogWarning("Correo de identidad {Id}, intento {Intento}, error {Tipo}.", id, attempts, ex.GetType().Name);
            return true;
        }
        await current.ExecuteUpdateAsync(set => set.SetProperty(n => n.EnviadaUtc, DateTime.UtcNow)
            .SetProperty(n => n.TokenProtegido, (string?)null).SetProperty(n => n.LeaseId, (string?)null)
            .SetProperty(n => n.LeaseExpiraUtc, (DateTime?)null), ct);
        return true;
    }
}
