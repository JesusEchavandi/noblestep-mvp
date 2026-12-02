using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Models;

namespace NobleStep.Api.Data;

public partial class AppDbContext
{
    public DbSet<ZonaEnvio> ZonasEnvio => Set<ZonaEnvio>();
    public DbSet<EvidenciaPagoPedido> EvidenciasPagoPedido => Set<EvidenciaPagoPedido>();
    public DbSet<MovimientoPagoPedido> MovimientosPagoPedido => Set<MovimientoPagoPedido>();
    public DbSet<DocumentoFiscalPedido> DocumentosFiscalesPedido => Set<DocumentoFiscalPedido>();

    partial void ConfigurarComercio(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ZonaEnvio>(e =>
        {
            e.ToTable("zonas_envio");
            e.Property(x => x.CodigoDistrito).HasMaxLength(6);
            e.Property(x => x.Ciudad).HasMaxLength(80);
            e.Property(x => x.Distrito).HasMaxLength(80);
            e.Property(x => x.Tarifa).HasPrecision(18, 2);
            e.HasIndex(x => x.CodigoDistrito).IsUnique();
        });
        modelBuilder.Entity<EvidenciaPagoPedido>(e =>
        {
            e.ToTable("evidencias_pago_pedido");
            e.Property(x => x.TipoContenido).HasMaxLength(30);
            e.Property(x => x.Estado).HasMaxLength(20);
            e.Property(x => x.Motivo).HasMaxLength(300);
            e.Property(x => x.Contenido).HasColumnType("mediumblob");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MovimientoPagoPedido>(e =>
        {
            e.ToTable("movimientos_pago_pedido");
            e.Property(x => x.Tipo).HasMaxLength(20);
            e.Property(x => x.Metodo).HasMaxLength(20);
            e.Property(x => x.Referencia).HasMaxLength(100);
            e.Property(x => x.Importe).HasPrecision(18, 2);
            e.Property(x => x.EvidenciaContenido).HasColumnType("mediumblob");
            e.Property(x => x.EvidenciaTipoContenido).HasMaxLength(30);
            e.Property(x => x.EvidenciaSha256).HasMaxLength(64);
            e.HasIndex(x => new { x.PedidoId, x.Tipo }).IsUnique();
            e.HasIndex(x => new { x.Metodo, x.Tipo, x.Referencia }).IsUnique();
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<DocumentoFiscalPedido>(e =>
        {
            e.ToTable("documentos_fiscales_pedido");
            e.Property(x => x.Tipo).HasMaxLength(20);
            e.Property(x => x.Serie).HasMaxLength(10);
            e.Property(x => x.Numero).HasMaxLength(15);
            e.Property(x => x.Contenido).HasColumnType("mediumblob");
            e.HasIndex(x => new { x.Tipo, x.Serie, x.Numero }).IsUnique();
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
