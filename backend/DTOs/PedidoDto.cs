using System.ComponentModel.DataAnnotations;

namespace NobleStep.Api.DTOs;

public class CrearPedidoDto
{
    // Cliente
    [Required(ErrorMessage = "El nombre completo es requerido")]
    [MaxLength(120, ErrorMessage = "El nombre completo no puede superar 120 caracteres")]
    [RegularExpression(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,120}$", ErrorMessage = "El nombre completo solo puede contener letras y espacios")]
    public string NombreCompletoCliente { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es requerido")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido")]
    [MaxLength(120, ErrorMessage = "El correo no puede superar 120 caracteres")]
    public string CorreoCliente { get; set; } = string.Empty;

    [Required(ErrorMessage = "El teléfono es requerido")]
    [RegularExpression(@"^\d{9}$", ErrorMessage = "El teléfono debe tener exactamente 9 dígitos")]
    public string TelefonoCliente { get; set; } = string.Empty;

    [Required(ErrorMessage = "La dirección es requerida")]
    [MaxLength(200, ErrorMessage = "La dirección no puede superar 200 caracteres")]
    public string DireccionCliente { get; set; } = string.Empty;

    [Required(ErrorMessage = "La ciudad es requerida")]
    [MaxLength(80, ErrorMessage = "La ciudad no puede superar 80 caracteres")]
    public string CiudadCliente { get; set; } = string.Empty;

    [Required(ErrorMessage = "El distrito es requerido")]
    [MaxLength(80, ErrorMessage = "El distrito no puede superar 80 caracteres")]
    public string DistritoCliente { get; set; } = string.Empty;

    [MaxLength(200, ErrorMessage = "La referencia no puede superar 200 caracteres")]
    public string? ReferenciaCliente { get; set; }

    [RegularExpression(@"^(\d{8}|\d{11})$", ErrorMessage = "El documento debe tener 8 u 11 dígitos")]
    public string? NumeroDocumentoCliente { get; set; }
    
    [Range(1, int.MaxValue)]
    public int? EnvioZonaId { get; set; }
    [MaxLength(2048)]
    public string? CotizacionId { get; set; }
    public decimal? TotalCotizado { get; set; }

    // Pago
    [Required(ErrorMessage = "El método de pago es requerido")]
    [RegularExpression(@"^(yape|transfer|efectivo)$", ErrorMessage = "El método de pago no es válido")]
    public string MetodoPago { get; set; } = string.Empty;

    [MaxLength(500, ErrorMessage = "El detalle de pago no puede superar 500 caracteres")]
    public string? DetallesPago { get; set; }

    [MaxLength(3000000, ErrorMessage = "El comprobante es demasiado grande")]
    public string? ComprobanteBase64 { get; set; } // Comprobante en Base64
    
    // Facturación
    [Required(ErrorMessage = "El tipo de comprobante es requerido")]
    [RegularExpression(@"^(Boleta|Factura)$", ErrorMessage = "El tipo de comprobante no es válido")]
    public string TipoComprobante { get; set; } = "Boleta";

    [MaxLength(150, ErrorMessage = "La razón social no puede superar 150 caracteres")]
    public string? NombreEmpresa { get; set; }

    [RegularExpression(@"^(10|20)\d{9}$", ErrorMessage = "El RUC debe tener 11 dígitos y empezar con 10 o 20")]
    public string? RucEmpresa { get; set; }

    [MaxLength(200, ErrorMessage = "La dirección de empresa no puede superar 200 caracteres")]
    public string? DireccionEmpresa { get; set; }
    
    // Productos
    [MinLength(1, ErrorMessage = "Debe enviar al menos un item")]
    public List<ItemPedidoDto> Items { get; set; } = new();
}

public class ItemPedidoDto
{
    [Range(1, int.MaxValue, ErrorMessage = "El producto es inválido")]
    public int ProductoId { get; set; }

    /// <summary>
    /// ID de la variante (talla) seleccionada por el cliente.
    /// Si es null, se descuenta del stock legacy del producto directamente.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = "La variante es inválida")]
    public int? VarianteId { get; set; }

    [Range(1, 999, ErrorMessage = "La cantidad debe ser al menos 1")]
    public int Cantidad { get; set; }
    // PrecioUnitario eliminado: el precio siempre se calcula desde la BD en el backend.
    // El cliente NO puede enviar ni manipular el precio.
}

public class RespuestaPedidoDto
{
    public int Id { get; set; }
    public string NumeroPedido { get; set; } = string.Empty;
    public string NombreCompletoCliente { get; set; } = string.Empty;
    public string CorreoCliente { get; set; } = string.Empty;
    public string TelefonoCliente { get; set; } = string.Empty;
    public string DireccionCliente { get; set; } = string.Empty;
    public string CiudadCliente { get; set; } = string.Empty;
    public string DistritoCliente { get; set; } = string.Empty;
    public string? ReferenciaCliente { get; set; }
    
    public decimal Subtotal { get; set; }
    public decimal CostoEnvio { get; set; }
    public decimal Total { get; set; }
    
    public string MetodoPago { get; set; } = string.Empty;
    public string EstadoPago { get; set; } = string.Empty;
    public string EstadoPedido { get; set; } = string.Empty;
    public string? UrlComprobantePago { get; set; }
    public string? NotasAdmin { get; set; }
    
    public string TipoComprobante { get; set; } = string.Empty;
    public string? NombreEmpresa { get; set; }
    public string? RucEmpresa { get; set; }
    
    public DateTime FechaPedido { get; set; }
    public DateTime? FechaEntrega { get; set; }
    public DateTime? ConfirmadoUtc { get; set; }
    public DateTime? DespachoProgramadoUtc { get; set; }
    public bool AlertaPagoSinPreparar { get; set; }
    
    public List<RespuestaDetallePedidoDto> Items { get; set; } = new();
}

public class RespuestaDetallePedidoDto
{
    public int Id { get; set; }
    public int ProductoId { get; set; }
    public string NombreProducto { get; set; } = string.Empty;
    public string CodigoProducto { get; set; } = string.Empty;
    public string? TallaProducto { get; set; }
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
}

public class ActualizarEstadoPedidoDto
{
    public string EstadoPedido { get; set; } = string.Empty;
    public DateTimeOffset? DespachoProgramado { get; set; }
    public bool? ReponerDevueltos { get; set; }
    public string? EstadoPago { get; set; }
    public string? NotasAdmin { get; set; }
}

public class FiltroPedidoDto
{
    public DateTime? FechaInicio { get; set; }
    public DateTime? FechaFin { get; set; }
    public string? EstadoPedido { get; set; }
    public string? EstadoPago { get; set; }
    public string? MetodoPago { get; set; }
    public string? TerminoBusqueda { get; set; }
}
