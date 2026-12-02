namespace NobleStep.Api.Models;

/// <summary>Transactional outbox; only snapshots needed for a customer email.</summary>
public sealed class NotificacionPedido
{
    public long Id { get; set; }
    public int PedidoId { get; set; }
    public string Clave { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string Correo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string NumeroPedido { get; set; } = "";
    public string EstadoPedido { get; set; } = "";
    public decimal Total { get; set; }
    public string ItemsJson { get; set; } = "[]";
    public DateTime CreadaUtc { get; set; }
    public DateTime DisponibleUtc { get; set; }
    public int Intentos { get; set; }
    public DateTime? EnviadaUtc { get; set; }
    public DateTime? AgotadaUtc { get; set; }
    public string? LeaseId { get; set; }
    public DateTime? LeaseExpiraUtc { get; set; }
}
