using NobleStep.Api.Helpers;
using System.ComponentModel.DataAnnotations;

namespace NobleStep.Api.DTOs;

public class RegistroEcommerceDto
{
    [Required(ErrorMessage = "El email es requerido")]
    [EmailAddress(ErrorMessage = "Email inválido")]
    [MaxLength(100)]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es requerida")]
    [ContrasenaSegura]
    [MaxLength(128)]
    public string Contrasena { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre completo es requerido")]
    [MaxLength(100)]
    [RegularExpression(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$", ErrorMessage = "El nombre completo solo puede contener letras y espacios")]
    public string NombreCompleto { get; set; } = string.Empty;

    [RegularExpression(@"^\d{9}$", ErrorMessage = "El teléfono debe tener exactamente 9 dígitos")]
    public string? Telefono { get; set; }
}

public class InicioSesionEcommerceDto
{
    [Required(ErrorMessage = "El email es requerido")]
    [EmailAddress(ErrorMessage = "Email inválido")]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es requerida")]
    public string Contrasena { get; set; } = string.Empty;
}

public class RespuestaAutenticacionEcommerceDto
{
    public string Token { get; set; } = string.Empty;
    public string TokenRefresco { get; set; } = string.Empty;
    public DateTime ExpiracionTokenRefresco { get; set; }
    public ClienteEcommerceDto Cliente { get; set; } = null!;
}

public class TokenRefrescoEcommerceDto
{
    public string TokenRefresco { get; set; } = string.Empty;
}

public class ClienteEcommerceDto
{
    public int Id { get; set; }
    public string Correo { get; set; } = string.Empty;
    public string NombreCompleto { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? NumeroDocumento { get; set; }
    public string? Direccion { get; set; }
    public string? Ciudad { get; set; }
    public string? Distrito { get; set; }
    public bool CorreoVerificado { get; set; }
    public DateTime CreadoEn { get; set; }
}

public class OlvidoContrasenaDto
{
    [Required(ErrorMessage = "El email es requerido")]
    [EmailAddress(ErrorMessage = "Email inválido")]
    public string Correo { get; set; } = string.Empty;
}

public class OlvidoContrasenaRespuestaDto
{
    public string Message { get; set; } = string.Empty;
    public int ExpiraEnMinutos { get; set; }
}

public class RestablecerContrasenaDto
{
    [Required(ErrorMessage = "El token es requerido")]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es requerida")]
    [ContrasenaSegura]
    [MaxLength(128, ErrorMessage = "La contraseña no puede superar 128 caracteres")]
    public string NuevaContrasena { get; set; } = string.Empty;
}

public class ActualizarPerfilDto
{
    [Required(ErrorMessage = "El nombre completo es requerido")]
    [MaxLength(100, ErrorMessage = "El nombre completo no puede superar 100 caracteres")]
    [RegularExpression(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$", ErrorMessage = "El nombre completo solo puede contener letras y espacios")]
    public string NombreCompleto { get; set; } = string.Empty;

    [RegularExpression(@"^\d{9}$", ErrorMessage = "El teléfono debe tener exactamente 9 dígitos")]
    public string? Telefono { get; set; }

    [RegularExpression(@"^(\d{8}|\d{11})$", ErrorMessage = "El documento debe tener 8 u 11 dígitos")]
    public string? NumeroDocumento { get; set; }

    [MaxLength(200, ErrorMessage = "La dirección no puede superar 200 caracteres")]
    public string? Direccion { get; set; }

    [MaxLength(80, ErrorMessage = "La ciudad no puede superar 80 caracteres")]
    public string? Ciudad { get; set; }

    [MaxLength(80, ErrorMessage = "El distrito no puede superar 80 caracteres")]
    public string? Distrito { get; set; }
}
