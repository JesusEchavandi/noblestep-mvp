using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Models;

namespace NobleStep.Api.Data;

public partial class AppDbContext
{
    public DbSet<SesionRefresco> SesionesRefresco => Set<SesionRefresco>();
    public DbSet<SesionCorreo> SesionesCorreo => Set<SesionCorreo>();
    partial void ConfigurarSesiones(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SesionCorreo>(e =>
        {
            e.ToTable("sesiones_correo");
            e.Property(x => x.Tipo).HasMaxLength(20);
            e.Property(x => x.Correo).HasMaxLength(100);
            e.Property(x => x.Nombre).HasMaxLength(100);
            e.Property(x => x.TokenProtegido).HasColumnType("text");
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.LeaseId).HasMaxLength(36);
            e.HasIndex(x => new { x.EnviadaUtc, x.AgotadaUtc, x.DisponibleUtc });
            e.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SesionRefresco>(e =>
        {
            e.HasIndex(x => x.Hash).IsUnique();
            e.HasIndex(x => x.FamiliaId);
        });
    }
}
