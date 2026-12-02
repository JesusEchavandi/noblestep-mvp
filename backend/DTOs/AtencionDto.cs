using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace NobleStep.Api.DTOs;

public sealed record AcuseAtencionDto(string Numero, string Estado);

public sealed class ReclamoDto : IValidatableObject
{
    [Required, RegularExpression("DNI|CE|PASAPORTE|RUC")]
    public string TipoDocumento { get; set; } = "";
    [Required, MaxLength(15)]
    public string NumeroDocumento { get; set; } = "";
    [Required, MaxLength(100)]
    public string Nombres { get; set; } = "";
    [Required, MaxLength(100)]
    public string Apellidos { get; set; } = "";
    [Required, EmailAddress, MaxLength(120)]
    public string Correo { get; set; } = "";
    [RegularExpression(@"^\d{9}$")]
    public string? Telefono { get; set; }
    [MaxLength(250)]
    public string? Direccion { get; set; }
    public bool MenorEdad { get; set; }
    [MaxLength(100)]
    public string? ApoderadoNombres { get; set; }
    [EmailAddress, MaxLength(120)]
    public string? ApoderadoCorreo { get; set; }
    [Required, RegularExpression("reclamo|queja")]
    public string TipoReclamacion { get; set; } = "";
    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal? MontoReclamado { get; set; }
    [Required, MaxLength(1000)]
    public string DescripcionProducto { get; set; } = "";
    [Required, MaxLength(2000)]
    public string DetalleReclamacion { get; set; } = "";
    [MaxLength(1000)]
    public string? PedidoAccion { get; set; }
    public bool AceptaTerminos { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var patron = TipoDocumento switch
        {
            "DNI" => @"^[0-9]{8}$",
            "RUC" => @"^[0-9]{11}$",
            _ => "^[A-Za-z0-9]{6,15}$"
        };
        if (!Regex.IsMatch(NumeroDocumento ?? "", patron))
            yield return new ValidationResult("El número de documento no corresponde al tipo indicado.", [nameof(NumeroDocumento)]);

        if (!AceptaTerminos)
            yield return new ValidationResult("Debes aceptar la política de privacidad.", [nameof(AceptaTerminos)]);

        if (MenorEdad && (string.IsNullOrWhiteSpace(ApoderadoNombres) ||
            string.IsNullOrWhiteSpace(ApoderadoCorreo)))
            yield return new ValidationResult("Indica los datos del apoderado.", [nameof(ApoderadoNombres), nameof(ApoderadoCorreo)]);
    }
}

public sealed class ResolverSolicitudDto
{
    [Required, MaxLength(2000)]
    public string Respuesta { get; set; } = "";
}
