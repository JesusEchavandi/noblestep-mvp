using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ServiceFilter(typeof(BrowserSessionFilter))]
[Route("api/ecommerce/auth")]
public class AutenticacionEcommerceController : ControllerBase
{
    private static readonly Regex NombreRegex = new(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$", RegexOptions.Compiled);
    private static readonly Regex TelefonoRegex = new(@"^\d{9}$", RegexOptions.Compiled);

    private readonly AppDbContext _context;
    private readonly TokenService _tokenService;
    private readonly IServicioCorreo _servicioCorreo;
    private readonly ILogger<AutenticacionEcommerceController> _logger;
    private readonly IConfiguration _configuration;
    private readonly IDataProtectionProvider? _proteccion;

    public AutenticacionEcommerceController(
        AppDbContext context,
        TokenService tokenService,
        IServicioCorreo servicioCorreo,
        ILogger<AutenticacionEcommerceController> logger,
        IConfiguration configuration,
        IDataProtectionProvider? proteccion = null)
    {
        _context = context;
        _tokenService = tokenService;
        _servicioCorreo = servicioCorreo;
        _logger = logger;
        _configuration = configuration;
        _proteccion = proteccion;
    }

    // POST: api/ecommerce/auth/register
    [HttpPost("register")]
    [EnableRateLimiting("register")]
    public async Task<ActionResult<RespuestaAutenticacionEcommerceDto>> Registrar([FromBody] RegistroEcommerceDto? dto)
    {
        try
        {
            if (dto == null)
            {
                return BadRequest(new { message = "Datos de registro inválidos" });
            }

            if (string.IsNullOrWhiteSpace(dto.Correo) || !dto.Correo.Contains("@"))
            {
                return BadRequest(new { message = "Email inválido" });
            }

            if (!ContrasenaSeguraAttribute.EsValida(dto.Contrasena))
            {
                return BadRequest(new { message = ContrasenaSeguraAttribute.Mensaje });
            }

            if (string.IsNullOrWhiteSpace(dto.NombreCompleto))
            {
                return BadRequest(new { message = "El nombre completo es requerido" });
            }

            var correo = dto.Correo.Trim().ToLowerInvariant();
            var nombreCompleto = dto.NombreCompleto.Trim();
            var telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : Regex.Replace(dto.Telefono, @"\D", "");

            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo))
                return BadRequest(new { message = "Email inválido" });

            if (!NombreRegex.IsMatch(nombreCompleto))
                return BadRequest(new { message = "El nombre completo solo debe contener letras y espacios" });

            if (telefono != null && !TelefonoRegex.IsMatch(telefono))
                return BadRequest(new { message = "El teléfono debe tener exactamente 9 dígitos" });

            // Verificar email Y hacer hash en PARALELO
            var emailCheckTask = _context.ClientesEcommerce
                .AnyAsync(c => c.Correo.ToLower() == correo);

            var hashTask = Task.Run(() =>
                BCrypt.Net.BCrypt.HashPassword(dto.Contrasena, workFactor: 10));

            await Task.WhenAll(emailCheckTask, hashTask);

            if (emailCheckTask.Result)
            {
                return BadRequest(new { message = "Este email ya está registrado" });
            }

            var hashContrasena = hashTask.Result;

            var cliente = new ClienteEcommerce
            {
                Correo = correo,
                HashContrasena = hashContrasena,
                NombreCompleto = nombreCompleto,
                Telefono = telefono,
                Activo = true,
                CorreoVerificado = false,
                FechaCreacion = DateTimeHelper.GetPeruDateTime(),
                FechaActualizacion = DateTimeHelper.GetPeruDateTime()
            };

            _context.ClientesEcommerce.Add(cliente);
            SesionesCorreo.Bienvenida(_context, cliente);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException dbEx) when (
                dbEx.InnerException?.Message.Contains("Duplicate entry") == true ||
                dbEx.InnerException?.Message.Contains("UNIQUE constraint") == true ||
                dbEx.InnerException?.Message.Contains("unique_email") == true ||
                dbEx.InnerException?.Message.Contains("IX_") == true)
            {
                _logger.LogWarning("Intento de registro con email duplicado (race condition): {Correo}", dto.Correo);
                return BadRequest(new { message = "Este email ya está registrado" });
            }

            var emitida = await new SesionesService(_context).IniciarAsync(cliente);
            var token = _tokenService.GenerarTokenEcommerce(cliente, emitida.Sesion);
            var refreshToken = emitida.Token;
            var refreshExpires = emitida.Sesion.VenceUtc;

            var response = new RespuestaAutenticacionEcommerceDto
            {
                Token = token,
                TokenRefresco = refreshToken,
                ExpiracionTokenRefresco = refreshExpires,
                Cliente = new ClienteEcommerceDto
                {
                    Id = cliente.Id,
                    Correo = cliente.Correo,
                    NombreCompleto = cliente.NombreCompleto,
                    Telefono = cliente.Telefono,
                    NumeroDocumento = cliente.NumeroDocumento,
                    Direccion = cliente.Direccion,
                    Ciudad = cliente.Ciudad,
                    Distrito = cliente.Distrito,
                    CorreoVerificado = cliente.CorreoVerificado,
                    CreadoEn = cliente.FechaCreacion
                }
            };

            _logger.LogInformation("Nuevo cliente registrado: {Correo}", cliente.Correo);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante el registro");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // POST: api/ecommerce/auth/login
    [HttpPost("login")]
    [ServiceFilter(typeof(LoginIdentityFilter), Order = -1000)]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<RespuestaAutenticacionEcommerceDto>> IniciarSesion([FromBody] InicioSesionEcommerceDto? dto)
    {
        try
        {
            if (dto == null)
            {
                return BadRequest(new { message = "Datos de login inválidos" });
            }

            if (string.IsNullOrWhiteSpace(dto.Correo) || string.IsNullOrWhiteSpace(dto.Contrasena))
            {
                return BadRequest(new { message = "Email y contraseña son requeridos" });
            }

            var correo = dto.Correo.Trim().ToLowerInvariant();
            var contrasena = dto.Contrasena;

            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo))
                return BadRequest(new { message = "Email inválido" });

            var cliente = await _context.ClientesEcommerce
                .FirstOrDefaultAsync(c => c.Correo.ToLower() == correo);

            if (cliente == null)
            {
                return Unauthorized(new { message = "Email o contraseña incorrectos" });
            }

            if (!cliente.Activo)
            {
                return Unauthorized(new { message = "Esta cuenta está desactivada" });
            }

            if (!BCrypt.Net.BCrypt.Verify(contrasena, cliente.HashContrasena))
            {
                return Unauthorized(new { message = "Email o contraseña incorrectos" });
            }

            var emitida = await new SesionesService(_context).IniciarAsync(cliente);
            var token = _tokenService.GenerarTokenEcommerce(cliente, emitida.Sesion);
            var refreshToken = emitida.Token;
            var refreshExpires = emitida.Sesion.VenceUtc;

            var response = new RespuestaAutenticacionEcommerceDto
            {
                Token = token,
                TokenRefresco = refreshToken,
                ExpiracionTokenRefresco = refreshExpires,
                Cliente = new ClienteEcommerceDto
                {
                    Id = cliente.Id,
                    Correo = cliente.Correo,
                    NombreCompleto = cliente.NombreCompleto,
                    Telefono = cliente.Telefono,
                    NumeroDocumento = cliente.NumeroDocumento,
                    Direccion = cliente.Direccion,
                    Ciudad = cliente.Ciudad,
                    Distrito = cliente.Distrito,
                    CorreoVerificado = cliente.CorreoVerificado,
                    CreadoEn = cliente.FechaCreacion
                }
            };

            _logger.LogInformation("Cliente autenticado: {Correo}", cliente.Correo);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante el login");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // POST: api/ecommerce/auth/refresh-token
    [HttpPost("refresh-token")]
    [EnableRateLimiting("refresh")]
    public async Task<ActionResult<RespuestaAutenticacionEcommerceDto>> RefrescarToken([FromBody] TokenRefrescoEcommerceDto dto)
    {
        try
        {
            var emitida = await new SesionesService(_context).RenovarAsync(dto.TokenRefresco, true);
            if (emitida == null) return Unauthorized(new { message = "Refresh token inválido, vencido o reutilizado." });
            var cliente = await _context.ClientesEcommerce.AsNoTracking().SingleAsync(c => c.Id == emitida.Sesion.TitularId);
            var nuevoJwt = _tokenService.GenerarTokenEcommerce(cliente, emitida.Sesion);
            var nuevoRefreshToken = emitida.Token;
            var nuevaExpiracion = emitida.Sesion.VenceUtc;

            var response = new RespuestaAutenticacionEcommerceDto
            {
                Token = nuevoJwt,
                TokenRefresco = nuevoRefreshToken,
                ExpiracionTokenRefresco = nuevaExpiracion,
                Cliente = new ClienteEcommerceDto
                {
                    Id = cliente.Id,
                    Correo = cliente.Correo,
                    NombreCompleto = cliente.NombreCompleto,
                    Telefono = cliente.Telefono,
                    NumeroDocumento = cliente.NumeroDocumento,
                    Direccion = cliente.Direccion,
                    Ciudad = cliente.Ciudad,
                    Distrito = cliente.Distrito,
                    CorreoVerificado = cliente.CorreoVerificado,
                    CreadoEn = cliente.FechaCreacion
                }
            };

            _logger.LogInformation("Refresh token rotado para: {Correo}", cliente.Correo);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en refresh-token");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // POST: api/ecommerce/auth/logout
    [Authorize]
    [HttpPost("logout")]
    public async Task<ActionResult> CerrarSesion()
    {
        try
        {
            var clienteId = ObtenerClienteIdDesdeToken();
            if (clienteId == null)
                return Unauthorized(new { message = "No autorizado" });

            var cliente = await _context.ClientesEcommerce
                .FirstOrDefaultAsync(c => c.Id == clienteId.Value);

            if (cliente != null)
            {
                cliente.VersionSesion++;
                cliente.HashTokenRefresco = null;
                cliente.ExpiracionTokenRefresco = null;
                cliente.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
                await _context.SaveChangesAsync();
            }

            _logger.LogInformation("Cliente cerró sesión: {ClienteId}", clienteId);
            return Ok(new { message = "Sesión cerrada exitosamente" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en logout");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // POST: api/ecommerce/auth/forgot-password
    [HttpPost("forgot-password")]
    [EnableRateLimiting("forgot-password")]
    public async Task<ActionResult> OlvidoContrasena([FromBody] OlvidoContrasenaDto dto)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dto.Correo))
            {
                return BadRequest(new { message = "El email es requerido" });
            }

            var correo = dto.Correo.Trim().ToLowerInvariant();
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo))
                return BadRequest(new { message = "Email inválido" });

            var cliente = await _context.ClientesEcommerce
                .FirstOrDefaultAsync(c => c.Correo.ToLower() == correo);

            var minutosExpiracion = _configuration.GetValue<int?>("App:PasswordResetTokenMinutes") ?? 15;
            if (minutosExpiracion < 5)
            {
                minutosExpiracion = 15;
            }

            if (cliente != null)
            {
                var tokenRestablecimiento = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tokenRestablecimiento)));

                cliente.TokenRecuperacion = tokenHash;
                cliente.ExpiracionRecuperacion = DateTime.UtcNow.AddMinutes(minutosExpiracion);
                cliente.FechaActualizacion = DateTimeHelper.GetPeruDateTime();

                if (_proteccion == null) throw new InvalidOperationException("Falta protección de datos para la cola de recuperación.");
                SesionesCorreo.Recuperacion(_context, cliente, tokenRestablecimiento, _proteccion);
                await _context.SaveChangesAsync();
            }

            return Ok(new OlvidoContrasenaRespuestaDto
            {
                Message = "Si el correo está registrado, recibirás un enlace para restablecer tu contraseña.",
                ExpiraEnMinutos = minutosExpiracion
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en forgot-password");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // POST: api/ecommerce/auth/reset-password
    [HttpPost("reset-password")]
    [EnableRateLimiting("forgot-password")]
    public async Task<ActionResult> RestablecerContrasena([FromBody] RestablecerContrasenaDto dto)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dto.Token))
            {
                return BadRequest(new { message = "Token inválido" });
            }

            if (!ContrasenaSeguraAttribute.EsValida(dto.NuevaContrasena))
            {
                return BadRequest(new { message = ContrasenaSeguraAttribute.Mensaje });
            }

            var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dto.Token)));
            var cliente = await _context.ClientesEcommerce
                .FirstOrDefaultAsync(c => c.TokenRecuperacion == tokenHash);

            if (cliente == null)
            {
                return BadRequest(new
                {
                    message = "Este enlace no es valido. Es posible que haya sido reemplazado por una nueva solicitud o que ya no corresponda al ultimo correo enviado."
                });
            }

            if (cliente.ExpiracionRecuperacion == null || cliente.ExpiracionRecuperacion < DateTime.UtcNow)
            {
                return BadRequest(new
                {
                    message = "El enlace de recuperacion ya vencio. Solicita uno nuevo para continuar."
                });
            }

            cliente.HashContrasena = BCrypt.Net.BCrypt.HashPassword(dto.NuevaContrasena);
            cliente.TokenRecuperacion = null;
            cliente.VersionSesion++;
            cliente.HashTokenRefresco = null;
            cliente.ExpiracionTokenRefresco = null;
            cliente.ExpiracionRecuperacion = null;
            cliente.FechaActualizacion = DateTimeHelper.GetPeruDateTime();

            await _context.SaveChangesAsync();

            _logger.LogInformation("Contraseña restablecida para: {Correo}", cliente.Correo);
            return Ok(new { message = "Contraseña restablecida exitosamente" });
        }
        catch (DbUpdateConcurrencyException)
        {
            return BadRequest(new { message = "El enlace ya se utilizó o fue reemplazado. Solicita uno nuevo." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en reset-password");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // GET: api/ecommerce/auth/profile
    [Authorize]
    [HttpGet("profile")]
    public async Task<ActionResult<ClienteEcommerceDto>> ObtenerPerfil()
    {
        try
        {
            var clienteId = ObtenerClienteIdDesdeToken();
            if (clienteId == null)
            {
                return Unauthorized(new { message = "No autorizado" });
            }

            var cliente = await _context.ClientesEcommerce
                .FirstOrDefaultAsync(c => c.Id == clienteId.Value);

            if (cliente == null)
            {
                return NotFound(new { message = "Cliente no encontrado" });
            }

            var response = new ClienteEcommerceDto
            {
                Id = cliente.Id,
                Correo = cliente.Correo,
                NombreCompleto = cliente.NombreCompleto,
                Telefono = cliente.Telefono,
                NumeroDocumento = cliente.NumeroDocumento,
                Direccion = cliente.Direccion,
                Ciudad = cliente.Ciudad,
                Distrito = cliente.Distrito,
                CorreoVerificado = cliente.CorreoVerificado,
                CreadoEn = cliente.FechaCreacion
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo perfil");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // PUT: api/ecommerce/auth/profile
    [Authorize]
    [HttpPut("profile")]
    public async Task<ActionResult<ClienteEcommerceDto>> ActualizarPerfil([FromBody] ActualizarPerfilDto dto)
    {
        try
        {
            var clienteId = ObtenerClienteIdDesdeToken();
            if (clienteId == null)
            {
                return Unauthorized(new { message = "No autorizado" });
            }

            var cliente = await _context.ClientesEcommerce
                .FirstOrDefaultAsync(c => c.Id == clienteId.Value);

            if (cliente == null)
            {
                return NotFound(new { message = "Cliente no encontrado" });
            }

            if (!string.IsNullOrWhiteSpace(dto.NombreCompleto))
            {
                var nombreCompleto = dto.NombreCompleto.Trim();
                if (!NombreRegex.IsMatch(nombreCompleto))
                    return BadRequest(new { message = "Nombre completo inválido" });

                cliente.NombreCompleto = nombreCompleto;
            }

            if (!string.IsNullOrWhiteSpace(dto.Telefono))
            {
                var telefono = Regex.Replace(dto.Telefono, @"\D", "");
                if (!TelefonoRegex.IsMatch(telefono))
                    return BadRequest(new { message = "El teléfono debe tener exactamente 9 dígitos" });
                cliente.Telefono = telefono;
            }
            else
            {
                cliente.Telefono = null;
            }

            if (!string.IsNullOrWhiteSpace(dto.NumeroDocumento))
            {
                var documento = Regex.Replace(dto.NumeroDocumento, @"\D", "");
                if (documento.Length is not (8 or 11))
                    return BadRequest(new { message = "El documento debe tener 8 u 11 dígitos" });
                cliente.NumeroDocumento = documento;
            }
            else
            {
                cliente.NumeroDocumento = null;
            }

            cliente.Direccion = string.IsNullOrWhiteSpace(dto.Direccion) ? null : dto.Direccion.Trim();
            cliente.Ciudad = string.IsNullOrWhiteSpace(dto.Ciudad) ? null : dto.Ciudad.Trim();
            cliente.Distrito = string.IsNullOrWhiteSpace(dto.Distrito) ? null : dto.Distrito.Trim();
            cliente.FechaActualizacion = DateTimeHelper.GetPeruDateTime();

            await _context.SaveChangesAsync();

            var response = new ClienteEcommerceDto
            {
                Id = cliente.Id,
                Correo = cliente.Correo,
                NombreCompleto = cliente.NombreCompleto,
                Telefono = cliente.Telefono,
                NumeroDocumento = cliente.NumeroDocumento,
                Direccion = cliente.Direccion,
                Ciudad = cliente.Ciudad,
                Distrito = cliente.Distrito,
                CorreoVerificado = cliente.CorreoVerificado,
                CreadoEn = cliente.FechaCreacion
            };

            _logger.LogInformation("Perfil actualizado para: {Correo}", cliente.Correo);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error actualizando perfil");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // POST: api/ecommerce/auth/set-cookie
    [Authorize]
    [HttpPost("set-cookie")]
    public IActionResult EstablecerCookie()
    {
        var useCookie = _configuration.GetValue<bool>("Auth:UseCookieAuth");
        if (!useCookie)
            return BadRequest(new { message = "Cookie auth no está habilitado en este entorno" });

        var token = Request.Headers["Authorization"].ToString().Replace("Bearer ", "");
        if (string.IsNullOrWhiteSpace(token))
            return BadRequest(new { message = "Token requerido" });

        var secure = _configuration.GetValue<bool>("Auth:CookieSecure");
        var sameSite = _configuration.GetValue<string>("Auth:CookieSameSite") ?? "Lax";
        var domain = _configuration.GetValue<string>("Auth:CookieDomain");

        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite == "Strict" ? SameSiteMode.Strict
                      : sameSite == "None" ? SameSiteMode.None
                      : SameSiteMode.Lax,
            Expires = DateTime.UtcNow.AddDays(7),
            Path = "/"
        };

        if (!string.IsNullOrWhiteSpace(domain))
            cookieOptions.Domain = domain;

        Response.Cookies.Append("ecommerce_token", token, cookieOptions);
        return Ok(new { message = "Cookie establecida correctamente" });
    }

    private int? ObtenerClienteIdDesdeToken()
    {
        var clienteIdClaim = User.FindFirst("customerId");
        if (clienteIdClaim != null && int.TryParse(clienteIdClaim.Value, out var clienteId))
        {
            return clienteId;
        }
        return null;
    }
}
