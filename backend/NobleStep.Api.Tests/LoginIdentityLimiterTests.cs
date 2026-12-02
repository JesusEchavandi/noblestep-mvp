using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using NobleStep.Api.Controllers;
using NobleStep.Api.DTOs;
using NobleStep.Api.Services;

namespace NobleStep.Api.Tests;

public class LoginIdentityLimiterTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private static LoginIdentityLimiter Create(Clock? clock = null, int capacity = 10_000) => new(
        Options.Create(new LoginIdentityLimitOptions { Attempts = 5, WindowMinutes = 1, MaxIdentities = capacity }), clock);

    private static async Task<ActionExecutingContext> Login(LoginIdentityLimiter limiter, string ip, string name)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(action, new List<IFilterMetadata>(),
            new Dictionary<string, object?> { ["dto"] = new InicioSesionDto { NombreUsuario = name, Contrasena = "never-retained" } }, new object());
        await new LoginIdentityFilter(limiter).OnActionExecutionAsync(context,
            () => Task.FromResult(new ActionExecutedContext(action, new List<IFilterMetadata>(), new object())));
        return context;
    }

    [Fact]
    public async Task MismaIdentidad_SeBloqueaAunqueCambieLaIp()
    {
        var limiter = Create();
        for (var attempt = 1; attempt <= 5; attempt++) Assert.Null((await Login(limiter, $"192.0.2.{attempt}", "admin")).Result);
        var rejected = await Login(limiter, "198.51.100.1", " ADMIN ");
        Assert.Equal(429, Assert.IsType<ObjectResult>(rejected.Result).StatusCode);
        Assert.True(int.Parse(rejected.HttpContext.Response.Headers.RetryAfter!) > 0);
    }

    [Fact]
    public async Task IdentidadesDistintas_TienenPresupuestoPropio_YNoSeRetiraPoliticaIp()
    {
        var limiter = Create();
        for (var attempt = 0; attempt < 5; attempt++) Assert.Null((await Login(limiter, "192.0.2.1", "admin")).Result);
        Assert.Null((await Login(limiter, "192.0.2.1", "seller")).Result);
        Assert.Equal("login", typeof(AutenticacionController).GetMethod(nameof(AutenticacionController.Login))!
            .GetCustomAttributes(typeof(EnableRateLimitingAttribute), true).Cast<EnableRateLimitingAttribute>().Single().PolicyName);
        Assert.Equal("login", typeof(AutenticacionEcommerceController).GetMethod(nameof(AutenticacionEcommerceController.IniciarSesion))!
            .GetCustomAttributes(typeof(EnableRateLimitingAttribute), true).Cast<EnableRateLimitingAttribute>().Single().PolicyName);
    }

    [Fact]
    public void PresupuestosDeClienteYPersonal_SonIndependientes()
    {
        var limiter = Create();
        for (var i = 0; i < 5; i++) Assert.True(limiter.TryAcquire(false, "same@example.invalid", out _));
        Assert.False(limiter.TryAcquire(false, "same@example.invalid", out _));
        Assert.True(limiter.TryAcquire(true, "same@example.invalid", out _));
    }

    [Fact]
    public void MemoriaAcotada_NoExpulsaIdentidadesActivasParaPermitirBypass()
    {
        var clock = new Clock();
        var limiter = Create(clock, 2);
        Assert.True(limiter.TryAcquire(false, "first", out _));
        Assert.True(limiter.TryAcquire(false, "second", out _));
        Assert.False(limiter.TryAcquire(false, "third", out _));
        Assert.Equal(2, limiter.PartitionCount);
        clock.Now = clock.Now.AddMinutes(1);
        Assert.True(limiter.TryAcquire(false, "third", out _));
        Assert.True(limiter.PartitionCount <= 2);
    }

    [Fact]
    public void IntentosConcurrentes_NoSobrepasanElLimite()
    {
        var limiter = Create();
        var accepted = 0;
        Parallel.For(0, 100, _ => { if (limiter.TryAcquire(false, "admin", out var retry)) Interlocked.Increment(ref accepted); });
        Assert.Equal(5, accepted);
    }
}
