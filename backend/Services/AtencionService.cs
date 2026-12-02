using System.Text.Json;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

public sealed class AtencionService(AppDbContext context)
{
    public async Task<AcuseAtencionDto> RegistrarAsync(
        string tipo, string correo, object contenido, CancellationToken cancellationToken)
    {
        var ahora = DateTime.UtcNow;
        var solicitud = new SolicitudAtencion
        {
            Tipo = tipo,
            Correo = correo.Trim(),
            ContenidoJson = JsonSerializer.Serialize(contenido, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            CreadaUtc = ahora
        };

        context.Add(solicitud);
        Encolar(solicitud.Id, "Acuse", ahora);
        Auditar("Registro", solicitud.Id, null);
        await context.SaveChangesAsync(cancellationToken);
        return new AcuseAtencionDto(solicitud.Id, solicitud.Estado);
    }

    public void Encolar(string id, string tipo, DateTime ahora)
    {
        context.Add(new NotificacionAtencion
        {
            SolicitudId = id,
            Tipo = tipo,
            DisponibleUtc = ahora
        });
    }

    public void Auditar(string accion, string solicitudId, int? usuarioId)
    {
        context.AuditLogs.Add(new AuditLog
        {
            Accion = accion,
            Entidad = nameof(SolicitudAtencion),
            DatosAdicionales = JsonSerializer.Serialize(new { solicitudId }),
            UsuarioId = usuarioId
        });
    }
}

public static class AtencionRegistration
{
    public static IServiceCollection AddAtencion(this IServiceCollection services) =>
        services.AddScoped<AtencionService>()
            .AddSingleton<ServicioCorreo>()
            .AddHostedService<NotificacionesAtencionWorker>();
}
