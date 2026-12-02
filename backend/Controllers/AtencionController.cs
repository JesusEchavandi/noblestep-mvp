using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Models;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/shop/claims")]
[EnableRateLimiting("atencion")]
public sealed class ReclamosController(AtencionService atencion) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(32 * 1024)]
    public async Task<ActionResult<AcuseAtencionDto>> Registrar(
        ReclamoDto solicitud, CancellationToken cancellationToken)
    {
        if (!solicitud.MenorEdad)
        {
            solicitud.ApoderadoCorreo = null;
            solicitud.ApoderadoNombres = null;
        }
        var resultado = await atencion.RegistrarAsync(
            solicitud.TipoReclamacion, solicitud.Correo, solicitud, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, resultado);
    }
}

[ApiController]
[Authorize(Roles = "Administrador")]
[Route("api/admin/support")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AtencionAdminController(
    AppDbContext context, AtencionService atencion) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(
        CancellationToken cancellationToken, int page = 1, string? estado = null)
    {
        const int pageSize = 30;
        if (page is < 1 or > 10000 || estado is not (null or "Pendiente" or "Resuelta"))
            return BadRequest(new { message = "Filtro o página inválidos." });

        var consulta = context.Set<SolicitudAtencion>().AsNoTracking();
        if (estado != null)
            consulta = consulta.Where(s => s.Estado == estado);

        var filas = await consulta.OrderByDescending(s => s.CreadaUtc).ThenByDescending(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1)
            .Select(s => new { s.Id, s.Tipo, s.Estado, s.CreadaUtc, s.ResueltaUtc })
            .ToListAsync(cancellationToken);
        return Ok(new
        {
            items = filas.Take(pageSize).Select(s => new
            {
                s.Id,
                s.Tipo,
                s.Estado,
                CreadaUtc = DateTime.SpecifyKind(s.CreadaUtc, DateTimeKind.Utc)
            }),
            hasNextPage = filas.Count > pageSize
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
            return Forbid();
        var fila = await context.Set<SolicitudAtencion>().AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == id.ToString(), cancellationToken);
        if (fila == null)
            return NotFound();

        var notificaciones = await context.Set<NotificacionAtencion>().AsNoTracking()
            .Where(n => n.SolicitudId == fila.Id).OrderBy(n => n.Id)
            .Select(n => new { n.Tipo, n.Intentos, n.EnviadaUtc, n.AgotadaUtc })
            .ToListAsync(cancellationToken);
        atencion.Auditar("Consulta", fila.Id, usuarioId);
        await context.SaveChangesAsync(cancellationToken);
        return Ok(new
        {
            fila.Id,
            fila.Tipo,
            fila.Estado,
            CreadaUtc = DateTime.SpecifyKind(fila.CreadaUtc, DateTimeKind.Utc),
            fila.ResueltaUtc,
            fila.ResueltaPor,
            fila.Respuesta,
            notificaciones,
            datos = JsonSerializer.Deserialize<JsonElement>(fila.ContenidoJson)
        });
    }

    [HttpPost("{id:guid}/resolve")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Resolver(Guid id, ResolverSolicitudDto solicitud, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
            return Forbid();
        var fila = await context.Set<SolicitudAtencion>().FindAsync([id.ToString()], cancellationToken);
        if (fila == null)
            return NotFound();

        if (fila.Estado != "Pendiente")
            return Conflict(new { message = "La solicitud ya fue resuelta." });

        fila.Respuesta = solicitud.Respuesta.Trim();
        fila.ResueltaUtc = DateTime.UtcNow;
        fila.ResueltaPor = usuarioId;
        fila.Estado = "Resuelta";
        atencion.Encolar(fila.Id, "Respuesta", fila.ResueltaUtc.Value);
        atencion.Auditar("Resolución", fila.Id, usuarioId);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return NoContent();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "La solicitud cambió. Actualiza la bandeja." });
        }
    }
}
