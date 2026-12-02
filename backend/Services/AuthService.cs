using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

/// <summary>
/// Servicio de autenticación para usuarios del sistema administrativo.
/// Maneja login, registro, refresh token y revocación.
/// </summary>
public class AuthService
{
    private readonly AppDbContext _context;
    private readonly TokenService _tokenService;

    public AuthService(AppDbContext context, TokenService tokenService)
    {
        _context = context;
        _tokenService = tokenService;
    }

    /// <summary>
    /// Autentica un usuario con sus credenciales y genera tokens de acceso.
    /// </summary>
    public async Task<RespuestaInicioSesionConRefrescoDto?> LoginAsync(InicioSesionDto inicioSesionDto)
    {
        var usuario = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.NombreUsuario == inicioSesionDto.NombreUsuario && u.Activo);

        if (usuario == null)
            return null;

        if (!VerificarContrasena(inicioSesionDto.Contrasena, usuario.HashContrasena))
            return null;

        var emitida = await new SesionesService(_context).IniciarAsync(usuario);
        var token = _tokenService.GenerarToken(usuario, emitida.Sesion);
        var expiracion = _tokenService.ObtenerExpiracionToken(emitida.Sesion.VenceUtc);
        var refreshTokenPlain = emitida.Token;

        return new RespuestaInicioSesionConRefrescoDto
        {
            Token = token,
            TokenRefresco = refreshTokenPlain,
            NombreUsuario = usuario.NombreUsuario,
            NombreCompleto = usuario.NombreCompleto,
            Rol = usuario.Rol,
            ExpiraEn = expiracion,
            ExpiracionTokenRefresco = emitida.Sesion.VenceUtc
        };
    }

    /// <summary>
    /// Renueva los tokens usando un refresh token válido (rotación de tokens).
    /// </summary>
    public async Task<RespuestaInicioSesionConRefrescoDto?> RefreshAsync(string refreshTokenPlain)
    {
        var emitida = await new SesionesService(_context).RenovarAsync(refreshTokenPlain, false);
        if (emitida == null) return null;
        var usuario = await _context.Usuarios.AsNoTracking().SingleAsync(u => u.Id == emitida.Sesion.TitularId);
        var token = _tokenService.GenerarToken(usuario, emitida.Sesion);
        var expiracion = _tokenService.ObtenerExpiracionToken(emitida.Sesion.VenceUtc);
        var nuevoRefreshTokenPlain = emitida.Token;
        var nuevaExpiracionRefresco = emitida.Sesion.VenceUtc;

        return new RespuestaInicioSesionConRefrescoDto
        {
            Token = token,
            TokenRefresco = nuevoRefreshTokenPlain,
            NombreUsuario = usuario.NombreUsuario,
            NombreCompleto = usuario.NombreCompleto,
            Rol = usuario.Rol,
            ExpiraEn = expiracion,
            ExpiracionTokenRefresco = nuevaExpiracionRefresco
        };
    }

    /// <summary>
    /// Revoca (invalida) un refresh token.
    /// </summary>
    public Task<bool> RevokeAsync(string refreshTokenPlain)
        => new SesionesService(_context).RevocarAsync(refreshTokenPlain, false);

    /// <summary>
    /// Registra un nuevo usuario en el sistema administrativo.
    /// </summary>
    public async Task<Usuario?> RegisterAsync(RegistroDto registroDto)
    {
        if (await _context.Usuarios.AnyAsync(u => u.NombreUsuario == registroDto.NombreUsuario))
            return null;

        var usuario = new Usuario
        {
            NombreUsuario = registroDto.NombreUsuario,
            HashContrasena = HashearContrasena(registroDto.Contrasena),
            NombreCompleto = registroDto.NombreCompleto,
            Correo = registroDto.Correo,
            Rol = registroDto.Rol,
            Activo = true
        };

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();

        return usuario;
    }

    private static string HashearContrasena(string contrasena)
        => BCrypt.Net.BCrypt.HashPassword(contrasena);

    private static bool VerificarContrasena(string contrasena, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(contrasena, hash); }
        catch { return false; }
    }
}
