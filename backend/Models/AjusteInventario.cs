using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace NobleStep.Api.Models;
[Table("ajustes_inventario")]
public sealed class AjusteInventario
{
    [Key, MaxLength(32)] public string Clave { get; set; } = "";
    [MaxLength(64)] public string HashSolicitud { get; set; } = "";
    public int ProductoId { get; set; }
    public int VarianteId { get; set; }
    public int UsuarioId { get; set; }
    public int DisponibleAnterior { get; set; }
    public int DisponibleNuevo { get; set; }
    public int Reservado { get; set; }
    public DateTime CreadoUtc { get; set; }
}
