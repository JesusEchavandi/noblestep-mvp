using System.ComponentModel.DataAnnotations;

namespace NobleStep.Api.Models;

public sealed class SolicitudAtencion
{
    [MaxLength(36)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    [MaxLength(24)]
    public string Tipo { get; set; } = null!;
    [MaxLength(20), ConcurrencyCheck]
    public string Estado { get; set; } = "Pendiente";
    [MaxLength(120)]
    public string Correo { get; set; } = null!;
    public string ContenidoJson { get; set; } = null!;
    public DateTime CreadaUtc { get; set; }
    public DateTime? ResueltaUtc { get; set; }
    public int? ResueltaPor { get; set; }
    [MaxLength(2000)]
    public string? Respuesta { get; set; }
}

public sealed class NotificacionAtencion
{
    public long Id { get; set; }
    [MaxLength(36)]
    public string SolicitudId { get; set; } = null!;
    [MaxLength(20)]
    public string Tipo { get; set; } = null!;
    public int Intentos { get; set; }
    public DateTime DisponibleUtc { get; set; }
    public DateTime? EnviadaUtc { get; set; }
    public DateTime? AgotadaUtc { get; set; }
    [MaxLength(36)]
    public string? LeaseId { get; set; }
    public DateTime? LeaseExpiraUtc { get; set; }
}
