using System.Security.Claims;
using NobleStep.Api.Data;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

public static class AuditoriaOperacion
{
    // El caso de uso confirma el registro y el cambio de negocio juntos.
    public static void Agregar(AppDbContext db, ClaimsPrincipal? usuario, string accion,
        string entidad, int? id, string descripcion)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UsuarioId = int.TryParse(usuario?.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ? actor : null,
            Accion = accion,
            Entidad = entidad,
            EntidadId = id,
            Descripcion = descripcion
        });
    }
}
