using System.ComponentModel.DataAnnotations.Schema;

namespace NobleStep.Api.Models;

[Table("movimientos_inventario")]
public sealed class MovimientoInventario
{
    [Column("id")]
    public long Id { get; set; }
    [Column("producto_id")]
    public int ProductoId { get; set; }
    [Column("variante_id")]
    public int? VarianteId { get; set; }
    [Column("pedido_id")]
    public int? PedidoId { get; set; }
    [Column("usuario_id")]
    public int? UsuarioId { get; set; }
    [Column("motivo")]
    public string Motivo { get; set; } = "";
    [Column("detalle_motivo")]
    public string? DetalleMotivo { get; set; }
    [Column("cambio_disponible")]
    public int CambioDisponible { get; set; }
    [Column("cambio_reservado")]
    public int CambioReservado { get; set; }
    [Column("fecha_utc")]
    public DateTime FechaUtc { get; set; }
}
