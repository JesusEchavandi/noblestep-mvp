using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public class SesionesPersistentesTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Rotacion_ConservaVencimientoYGuardaSoloHashes()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var clock = new Clock();
        var service = new SesionesService(db, clock);
        var owner = await db.Usuarios.FirstAsync();
        var first = await service.IniciarAsync(owner);
        clock.Now = clock.Now.AddHours(7);
        var next = await service.RenovarAsync(first.Token, false);
        Assert.NotNull(next);
        Assert.Equal(first.Sesion.FamiliaId, next!.Sesion.FamiliaId);
        Assert.Equal(first.Sesion.VenceUtc, next.Sesion.VenceUtc);
        Assert.Equal(SesionesService.Hash(next.Token), next.Sesion.Hash);
        Assert.NotEqual(next.Token, next.Sesion.Hash);
        Assert.NotNull((await db.SesionesRefresco.FindAsync(first.Sesion.Id))!.ConsumidoUtc);
        clock.Now = clock.Now.AddHours(1);
        Assert.Null(await service.RenovarAsync(next.Token, false));
    }

    [Fact]
    public async Task Reutilizacion_RevocaSucesorPeroConservaOtraFamilia()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var service = new SesionesService(db);
        var owner = await db.Usuarios.FirstAsync();
        var stolen = await service.IniciarAsync(owner);
        var otherDevice = await service.IniciarAsync(owner);
        var successor = await service.RenovarAsync(stolen.Token, false);
        Assert.NotNull(successor);
        Assert.Null(await service.RenovarAsync(stolen.Token, false));
        Assert.Null(await service.RenovarAsync(successor!.Token, false));
        Assert.False(await service.FamiliaActivaAsync(stolen.Sesion.FamiliaId, false, owner.Id, owner.VersionSesion));
        Assert.True(await service.FamiliaActivaAsync(otherDevice.Sesion.FamiliaId, false, owner.Id, owner.VersionSesion));
        Assert.NotNull(await service.RenovarAsync(otherDevice.Token, false));
    }

    [Fact]
    public async Task CambioDeVersion_InvalidaRenovacionDeTodasLasFamilias()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var service = new SesionesService(db);
        var owner = await db.Usuarios.FirstAsync();
        var first = await service.IniciarAsync(owner);
        var second = await service.IniciarAsync(owner);
        owner.VersionSesion++;
        await db.SaveChangesAsync();
        Assert.Null(await service.RenovarAsync(first.Token, false));
        Assert.Null(await service.RenovarAsync(second.Token, false));
    }

    [Fact]
    public async Task CerrarConTokenConsumido_RevocaLaFamilia()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var service = new SesionesService(db);
        var owner = await db.Usuarios.FirstAsync();
        var first = await service.IniciarAsync(owner);
        var next = await service.RenovarAsync(first.Token, false);
        Assert.True(await service.RevocarAsync(first.Token, false));
        Assert.Null(await service.RenovarAsync(next!.Token, false));
        Assert.False(await service.RevocarAsync(first.Token, true));
    }

    [Fact]
    public async Task Cliente_TieneTreintaDiasYNoPuedeRenovarEnAdministracion()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var owner = new ClienteEcommerce { Correo = "session@example.invalid", NombreCompleto = "Cliente Sesiones", HashContrasena = "test-only", Activo = true };
        db.ClientesEcommerce.Add(owner);
        await db.SaveChangesAsync();
        var clock = new Clock();
        var service = new SesionesService(db, clock);
        var session = await service.IniciarAsync(owner);
        Assert.Equal(clock.Now.UtcDateTime.AddDays(30), session.Sesion.VenceUtc);
        Assert.Null(await service.RenovarAsync(session.Token, false));
        Assert.NotNull(await service.RenovarAsync(session.Token, true));
    }

    [Fact]
    public void Jwt_NoSuperaElVencimientoAbsolutoDeSuFamilia()
    {
        var service = new TokenService(Options.Create(new JwtSettings { SecretKey = "TestSecretKeyAtLeast32CharactersLong!!", Issuer = "test", Audience = "test", ExpirationMinutes = 60 }));
        var session = new SesionRefresco { VenceUtc = DateTime.UtcNow.AddSeconds(20) };
        var token = new JwtSecurityTokenHandler().ReadJwtToken(service.GenerarToken(new Usuario { Id = 1 }, session));
        Assert.True(token.ValidTo <= session.VenceUtc);
        Assert.Equal(session.FamiliaId, token.Claims.Single(x => x.Type == "sessionFamily").Value);
        var regular = new JwtSecurityTokenHandler().ReadJwtToken(service.GenerarToken(new Usuario { Id = 1 }));
        Assert.True(regular.ValidTo <= DateTime.UtcNow.AddMinutes(15));
    }
    [Fact]
    public async Task Recuperacion_SePersisteCifradaJuntoConHashYVencimiento()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var token = "secret-reset-token-for-test";
        var owner = new ClienteEcommerce { Correo = "outbox@example.invalid", NombreCompleto = "Cliente Cola", HashContrasena = "test-only",
            TokenRecuperacion = SesionesService.Hash(token), ExpiracionRecuperacion = DateTime.UtcNow.AddMinutes(15) };
        db.ClientesEcommerce.Add(owner);
        var protection = new EphemeralDataProtectionProvider();
        SesionesCorreo.Recuperacion(db, owner, token, protection);
        await db.SaveChangesAsync();
        var queued = await db.SesionesCorreo.SingleAsync();
        Assert.Equal(owner.Id, queued.ClienteId);
        Assert.DoesNotContain(token, queued.TokenProtegido!);
        Assert.Equal(token, protection.CreateProtector(SesionesCorreo.Proposito).Unprotect(queued.TokenProtegido!));
        Assert.Equal(owner.TokenRecuperacion, queued.TokenHash);
        Assert.Equal(owner.ExpiracionRecuperacion, queued.VenceUtc);
        Assert.Null(queued.EnviadaUtc);
    }

}
