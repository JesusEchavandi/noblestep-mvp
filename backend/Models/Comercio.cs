namespace NobleStep.Api.Models;

public sealed class ZonaEnvio
{
    public int Id { get; set; }
    public string CodigoDistrito { get; set; } = "";
    public string Ciudad { get; set; } = "";
    public string Distrito { get; set; } = "";
    public decimal Tarifa { get; set; }
    public bool Contraentrega { get; set; }
    public bool Activa { get; set; } = true;
}

public sealed class EvidenciaPagoPedido
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public string TipoContenido { get; set; } = "";
    public byte[] Contenido { get; set; } = [];
    public string Estado { get; set; } = "EnRevision";
    public string? Motivo { get; set; }
    public DateTime CreadoUtc { get; set; }
}

public sealed class MovimientoPagoPedido
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public string Tipo { get; set; } = "";
    public string Metodo { get; set; } = "";
    public string Referencia { get; set; } = "";
    public decimal Importe { get; set; }
    public int UsuarioId { get; set; }
    public DateTime CreadoUtc { get; set; }
    public byte[]? EvidenciaContenido { get; set; }
    public string? EvidenciaTipoContenido { get; set; }
    public string? EvidenciaSha256 { get; set; }
}

public sealed class DocumentoFiscalPedido
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public string Tipo { get; set; } = "";
    public string Serie { get; set; } = "";
    public string Numero { get; set; } = "";
    public DateOnly FechaEmision { get; set; }
    public byte[] Contenido { get; set; } = [];
    public int UsuarioId { get; set; }
}
