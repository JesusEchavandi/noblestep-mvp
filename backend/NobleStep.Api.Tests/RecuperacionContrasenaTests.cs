using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NobleStep.Api.Controllers;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;
using Xunit;

namespace NobleStep.Api.Tests;

public class RecuperacionContrasenaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnlaceVencidoOAjeno_NoCambiaContrasenaNiSesion(bool vencido)
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var token = Guid.NewGuid().ToString();
        var cliente = new ClienteEcommerce {
            Correo = "test@example.invalid", NombreCompleto = "Cliente Prueba", HashContrasena = "original-hash", VersionSesion = 7,
            TokenRecuperacion = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(vencido ? token : "another-token"))),
            ExpiracionRecuperacion = DateTime.UtcNow.AddMinutes(vencido ? -1 : 15)
        };
        db.ClientesEcommerce.Add(cliente);
        await db.SaveChangesAsync();
        var controller = new AutenticacionEcommerceController(db,
            new TokenService(Options.Create(new JwtSettings())), Mock.Of<IServicioCorreo>(),
            NullLogger<AutenticacionEcommerceController>.Instance, new ConfigurationBuilder().Build());
        Assert.IsType<BadRequestObjectResult>(await controller.RestablecerContrasena(new RestablecerContrasenaDto { Token = token, NuevaContrasena = "NuevaFraseSegura2026" }));
        Assert.Equal("original-hash", cliente.HashContrasena);
        Assert.Equal(7, cliente.VersionSesion);
        Assert.NotNull(cliente.TokenRecuperacion);
    }
}
