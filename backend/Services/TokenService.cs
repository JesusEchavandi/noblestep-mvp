using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

/// <summary>
/// Servicio para generación y gestión de tokens JWT.
/// </summary>
public class TokenService
{
    private readonly JwtSettings _jwtSettings;

    public TokenService(IOptions<JwtSettings> jwtSettings)
    {
        _jwtSettings = jwtSettings.Value;
    }

    /// <summary>
    /// Genera un token JWT para un usuario del sistema administrativo.
    /// </summary>
    public string GenerarToken(Usuario usuario, SesionRefresco? sesion = null)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.NombreUsuario),
            new Claim(ClaimTypes.Email, usuario.Correo),
            new Claim(ClaimTypes.Role, usuario.Rol),
            new Claim("sessionVersion", usuario.VersionSesion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (sesion != null) claims = claims.Append(new Claim("sessionFamily", sesion.FamiliaId)).ToArray();

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: ObtenerExpiracionToken(sesion?.VenceUtc),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Genera un token JWT para clientes del ecommerce.
    /// Usa la misma clave y configuración que los tokens de admin (JwtSettings),
    /// garantizando que el middleware de autenticación los valide correctamente.
    /// </summary>
    public string GenerarTokenEcommerce(ClienteEcommerce cliente, SesionRefresco? sesion = null)
    {
        var claims = new[]
        {
            new Claim("customerId", cliente.Id.ToString()),
            new Claim(ClaimTypes.Email, cliente.Correo),
            new Claim(ClaimTypes.Name, cliente.NombreCompleto),
            new Claim("type", "ecommerce"),
            new Claim("sessionVersion", cliente.VersionSesion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (sesion != null) claims = claims.Append(new Claim("sessionFamily", sesion.FamiliaId)).ToArray();

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: ObtenerExpiracionToken(sesion?.VenceUtc),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Obtiene la fecha de expiración del token según la configuración.
    /// </summary>
    public DateTime ObtenerExpiracionToken(DateTime? limiteSesion = null)
    {
        var expira = DateTime.UtcNow.AddMinutes(Math.Clamp(_jwtSettings.ExpirationMinutes, 1, 15));
        var limite = limiteSesion.HasValue ? DateTime.SpecifyKind(limiteSesion.Value, DateTimeKind.Utc) : (DateTime?)null;
        return limite.HasValue && limite.Value < expira ? limite.Value : expira;
    }

    /// <summary>
    /// Genera un refresh token seguro (token plano para el cliente + hash SHA256 para la BD).
    /// </summary>
    public (string token, string hash, DateTime expiracion) GenerarRefreshTokenEcommerce()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var expiracion = DateTime.UtcNow.AddDays(30);
        return (token, hash, expiracion);
    }
}
