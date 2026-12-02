using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NobleStep.Api.Models;

[Table("sesiones_refresco")]
public sealed class SesionRefresco
{
    [Key, MaxLength(36)] public string Id { get; set; } = Guid.NewGuid().ToString();
    [MaxLength(36)] public string FamiliaId { get; set; } = Guid.NewGuid().ToString();
    [MaxLength(64)] public string Hash { get; set; } = "";
    public bool Cliente { get; set; }
    public int TitularId { get; set; }
    public int VersionSesion { get; set; }
    public DateTime CreadoUtc { get; set; }
    public DateTime VenceUtc { get; set; }
    public DateTime? ConsumidoUtc { get; set; }
    public DateTime? RevocadoUtc { get; set; }
}
