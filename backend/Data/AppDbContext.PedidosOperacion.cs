using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Models;

namespace NobleStep.Api.Data;

public partial class AppDbContext
{
    public DbSet<NotificacionPedido> NotificacionesPedido => Set<NotificacionPedido>();

    partial void ConfigurarPedidosOperacion(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificacionPedido>(e =>
        {
            e.ToTable("notificaciones_pedido");
            e.HasKey(n => n.Id);
            e.Property(n => n.Clave).HasMaxLength(100);
            e.HasIndex(n => n.Clave).IsUnique();
            e.Property(n => n.Tipo).HasMaxLength(20);
            e.Property(n => n.Correo).HasMaxLength(120);
            e.Property(n => n.Nombre).HasMaxLength(120);
            e.Property(n => n.NumeroPedido).HasMaxLength(50);
            e.Property(n => n.EstadoPedido).HasMaxLength(40);
            e.Property(n => n.Total).HasPrecision(18, 2);
            e.Property(n => n.ItemsJson).HasColumnType("longtext");
            e.Property(n => n.LeaseId).HasMaxLength(36);
            e.HasIndex(n => new { n.EnviadaUtc, n.AgotadaUtc, n.DisponibleUtc });
            e.HasOne<Pedido>().WithMany().HasForeignKey(n => n.PedidoId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
