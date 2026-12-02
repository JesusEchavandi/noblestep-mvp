using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Administrador")]
public class UsuariosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<UsuariosController> _logger;

    public UsuariosController(AppDbContext context, ILogger<UsuariosController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<UsuarioDto>>> GetUsuarios()
    {
        var usuarios = await _context.Usuarios
            .Select(u => new UsuarioDto
            {
                Id = u.Id,
                NombreUsuario = u.NombreUsuario,
                NombreCompleto = u.NombreCompleto,
                Correo = u.Correo,
                Rol = u.Rol,
                Activo = u.Activo,
                CreadoEn = u.FechaCreacion
            })
            .ToListAsync();

        return Ok(usuarios);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UsuarioDto>> GetUsuario(int id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario == null)
            return NotFound();

        var usuarioDto = new UsuarioDto
        {
            Id = usuario.Id,
            NombreUsuario = usuario.NombreUsuario,
            NombreCompleto = usuario.NombreCompleto,
            Correo = usuario.Correo,
            Rol = usuario.Rol,
            Activo = usuario.Activo,
            CreadoEn = usuario.FechaCreacion
        };

        return Ok(usuarioDto);
    }

    [HttpPost]
    public async Task<ActionResult<UsuarioDto>> CrearUsuario([FromBody] CrearUsuarioDto crearDto)
    {
        // Verificar si el nombre de usuario ya existe
        if (await _context.Usuarios.AnyAsync(u => u.NombreUsuario == crearDto.NombreUsuario))
        {
            return BadRequest(new { message = "El nombre de usuario ya existe" });
        }

        // Verificar si el email ya existe
        if (await _context.Usuarios.AnyAsync(u => u.Correo == crearDto.Correo))
        {
            return BadRequest(new { message = "El email ya está registrado" });
        }

        var usuario = new Usuario
        {
            NombreUsuario = crearDto.NombreUsuario,
            NombreCompleto = crearDto.NombreCompleto,
            Correo = crearDto.Correo,
            HashContrasena = BCrypt.Net.BCrypt.HashPassword(crearDto.Contrasena),
            Rol = crearDto.Rol,
            Activo = true
        };

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();

        var usuarioDto = new UsuarioDto
        {
            Id = usuario.Id,
            NombreUsuario = usuario.NombreUsuario,
            NombreCompleto = usuario.NombreCompleto,
            Correo = usuario.Correo,
            Rol = usuario.Rol,
            Activo = usuario.Activo,
            CreadoEn = usuario.FechaCreacion
        };

        return CreatedAtAction(nameof(GetUsuario), new { id = usuario.Id }, usuarioDto);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> ActualizarUsuario(int id, [FromBody] ActualizarUsuarioDto actualizarDto)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await BloquearUsuariosAsync();
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario == null)
            return NotFound();

        // Verificar si el nombre de usuario ya lo tiene otro usuario
        if (await _context.Usuarios.AnyAsync(u => u.NombreUsuario == actualizarDto.NombreUsuario && u.Id != id))
        {
            return BadRequest(new { message = "El nombre de usuario ya existe" });
        }

        // Verificar si el email ya lo tiene otro usuario
        if (await _context.Usuarios.AnyAsync(u => u.Correo == actualizarDto.Correo && u.Id != id))
        {
            return BadRequest(new { message = "El email ya está registrado" });
        }

        if (actualizarDto.Rol is not (RolesUsuario.Administrador or RolesUsuario.Vendedor))
            return BadRequest(new { message = "Rol inválido" });

        if ((!actualizarDto.Activo || actualizarDto.Rol != RolesUsuario.Administrador)
            && await EsUltimoAdministradorActivo(usuario))
            return BadRequest(new { message = "Debe quedar al menos un administrador activo" });

        if (!actualizarDto.Activo || usuario.Rol != actualizarDto.Rol ||
            !string.IsNullOrEmpty(actualizarDto.Contrasena))
        {
            usuario.VersionSesion++;
            usuario.HashTokenRefresco = null;
            usuario.ExpiracionTokenRefresco = null;
        }

        usuario.NombreUsuario = actualizarDto.NombreUsuario;
        usuario.NombreCompleto = actualizarDto.NombreCompleto;
        usuario.Correo = actualizarDto.Correo;
        usuario.Rol = actualizarDto.Rol;
        usuario.Activo = actualizarDto.Activo;

        // Actualizar contraseña solo si se proporciona
        if (!string.IsNullOrEmpty(actualizarDto.Contrasena))
        {
            usuario.HashContrasena = BCrypt.Net.BCrypt.HashPassword(actualizarDto.Contrasena);
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> EliminarUsuario(int id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario == null)
            return NotFound();

        // Obtener el ID del usuario que ejecuta la acción (admin logueado)
        var adminIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminIdClaim) || !int.TryParse(adminIdClaim, out int adminId))
            return Unauthorized();

        // No permitir que un admin se elimine a sí mismo
        if (id == adminId)
            return BadRequest(new { message = "No puedes eliminarte a ti mismo" });

        return await DesactivarUsuario(id);
    }

    [HttpPost("{id}/activate")]
    public async Task<IActionResult> ActivarUsuario(int id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario == null)
            return NotFound();

        usuario.Activo = true;
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpPost("{id}/deactivate")]
    public async Task<IActionResult> DesactivarUsuario(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await BloquearUsuariosAsync();
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario == null)
            return NotFound();

        if (await EsUltimoAdministradorActivo(usuario))
            return BadRequest(new { message = "Debe quedar al menos un administrador activo" });

        usuario.Activo = false;
        usuario.VersionSesion++;
        usuario.HashTokenRefresco = null;
        usuario.ExpiracionTokenRefresco = null;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    private async Task BloquearUsuariosAsync()
    {
        // Same lock order in every destructive route. Current reads avoid two admins
        // both observing the other as active and prevent lock-upgrade deadlocks.
        if (_context.Database.IsRelational())
        {
            _context.ChangeTracker.Clear();
            await _context.Usuarios.FromSqlRaw("SELECT * FROM usuarios ORDER BY id FOR UPDATE").ToListAsync();
        }
    }

    private async Task<bool> EsUltimoAdministradorActivo(Usuario usuario)
    {
        return usuario.Activo && usuario.Rol == RolesUsuario.Administrador &&
            !await _context.Usuarios.AnyAsync(u => u.Id != usuario.Id &&
                u.Activo && u.Rol == RolesUsuario.Administrador);
    }
}
