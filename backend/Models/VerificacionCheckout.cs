using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NobleStep.Api.Models;

[Table("verificaciones_checkout")]
public sealed class VerificacionCheckout
{
    [Key, MaxLength(64)] public string CorreoHash { get; set; } = "";
    [MaxLength(256)] public string? CodigoProtegido { get; set; }
    public DateTime CodigoVenceUtc { get; set; }
    public DateTime VentanaUtc { get; set; }
    public DateTime ReenvioUtc { get; set; }
    public int Envios { get; set; }
    public int Intentos { get; set; }
    [MaxLength(64)] public string? PruebaHash { get; set; }
    public DateTime PruebaVenceUtc { get; set; }
    [ConcurrencyCheck, MaxLength(32)] public string Version { get; set; } = "";
}
