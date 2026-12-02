using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Models;

namespace NobleStep.Api.Data;

public partial class AppDbContext
{
    partial void ConfigurarAtencion(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SolicitudAtencion>(entity =>
        {
            entity.ToTable("solicitudes_atencion");
            entity.HasIndex(row => new { row.Estado, row.CreadaUtc });
        });
        modelBuilder.Entity<NotificacionAtencion>(entity =>
        {
            entity.ToTable("notificaciones_atencion");
            entity.HasIndex(row => new { row.EnviadaUtc, row.AgotadaUtc, row.DisponibleUtc });
            entity.HasIndex(row => new { row.SolicitudId, row.Tipo }).IsUnique();
            entity.HasOne<SolicitudAtencion>().WithMany().HasForeignKey(row => row.SolicitudId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
