namespace NobleStep.Api.Models;

/// <summary>Durable identity mail. Reset secrets are encrypted and erased once no longer needed.</summary>
public sealed class SesionCorreo
{
    public long Id { get; set; }
    public int ClienteId { get; set; }
    public ClienteEcommerce Cliente { get; set; } = null!;
    public string Tipo { get; set; } = "";
    public string Correo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? TokenProtegido { get; set; }
    public string? TokenHash { get; set; }
    public DateTime? VenceUtc { get; set; }
    public DateTime CreadaUtc { get; set; }
    public DateTime DisponibleUtc { get; set; }
    public int Intentos { get; set; }
    public DateTime? EnviadaUtc { get; set; }
    public DateTime? AgotadaUtc { get; set; }
    public string? LeaseId { get; set; }
    public DateTime? LeaseExpiraUtc { get; set; }
}
