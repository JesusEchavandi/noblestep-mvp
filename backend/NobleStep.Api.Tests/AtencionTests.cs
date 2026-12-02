using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Controllers;
using NobleStep.Api.DTOs;
using NobleStep.Api.Models;
using NobleStep.Api.Services;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public sealed class AtencionTests
{
    [Fact]
    public async Task RegistrarSolicitud_ConservaAcuseYEncolaNotificacion()
    {
        using var db = TestDbContextFactory.Create();
        var servicio = new AtencionService(db);

        var acuse = await servicio.RegistrarAsync("contacto", "soporte@example.invalid",
            new { mensaje = "Consulta de demostración" }, CancellationToken.None);

        var solicitud = await db.Set<SolicitudAtencion>().SingleAsync();
        Assert.Equal(solicitud.Id, acuse.Numero);
        Assert.Equal("Pendiente", acuse.Estado);
        using var contenido = JsonDocument.Parse(solicitud.ContenidoJson);
        Assert.Equal("Consulta de demostración", contenido.RootElement.GetProperty("mensaje").GetString());
        var aviso = await db.Set<NotificacionAtencion>().SingleAsync();
        Assert.Equal("Acuse", aviso.Tipo);
        Assert.Equal(solicitud.Id, aviso.SolicitudId);
        var auditoria = await db.AuditLogs.SingleAsync();
        Assert.DoesNotContain("Consulta de demostración", auditoria.DatosAdicionales);
        Assert.DoesNotContain("soporte@example.invalid", auditoria.DatosAdicionales);
    }

    [Fact]
    public async Task ResolverSolicitud_RegistraAutorYRechazaUnaSegundaRespuesta()
    {
        using var db = TestDbContextFactory.Create();
        var servicio = new AtencionService(db);
        var acuse = await servicio.RegistrarAsync("reclamo", "cliente@example.invalid",
            new { detalle = "Demostración" }, CancellationToken.None);
        var admin = new AtencionAdminController(db, servicio)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "Pruebas"))
                }
            }
        };

        var id = Guid.Parse(acuse.Numero);
        var resolucion = await admin.Resolver(id, new ResolverSolicitudDto { Respuesta = "Respuesta original" }, CancellationToken.None);
        var duplicada = await admin.Resolver(id, new ResolverSolicitudDto { Respuesta = "Respuesta duplicada" }, CancellationToken.None);

        Assert.IsType<NoContentResult>(resolucion);
        Assert.IsType<ConflictObjectResult>(duplicada);
        var solicitud = await db.Set<SolicitudAtencion>().SingleAsync();
        Assert.Equal("Respuesta original", solicitud.Respuesta);
        Assert.Equal(1, solicitud.ResueltaPor);
        Assert.Equal(2, await db.Set<NotificacionAtencion>().CountAsync());
        Assert.Contains(await db.AuditLogs.ToListAsync(), registro => registro.UsuarioId == 1 && registro.Accion == "Resolución");
    }

    [Fact]
    public void ReclamoSinConsentimientoYConDniInvalido_NoPasaValidacion()
    {
        var reclamo = new ReclamoDto
        {
            TipoDocumento = "DNI",
            NumeroDocumento = "123",
            Nombres = "Nombre",
            Apellidos = "Apellido",
            Correo = "cliente@example.invalid",
            TipoReclamacion = "reclamo",
            DescripcionProducto = "Producto de demostración",
            DetalleReclamacion = "Detalle",
            AceptaTerminos = false
        };
        var resultados = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(reclamo, new ValidationContext(reclamo), resultados, true));
        Assert.Contains(resultados, resultado => resultado.MemberNames.Contains(nameof(ReclamoDto.NumeroDocumento)));
        Assert.Contains(resultados, resultado => resultado.MemberNames.Contains(nameof(ReclamoDto.AceptaTerminos)));
    }
}
