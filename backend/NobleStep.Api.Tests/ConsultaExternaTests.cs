using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using NobleStep.Api.Controllers;
using Xunit;

namespace NobleStep.Api.Tests;

public class ConsultaExternaTests
{
    private sealed class Handler(Func<HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(response());
    }
    private sealed class Factory(Func<HttpResponseMessage> response) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(response));
    }
    private static DniController Crear(Func<HttpResponseMessage> response, string token = "test-only")
        => new(new Factory(response), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ApiConsulta:Token"] = token }).Build());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RespuestaInvalida_NoSePresentaComoConsultaCorrecta(bool ruc)
    {
        var controller = Crear(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>upstream failure</html>") });
        var result = ruc ? await controller.ConsultarRuc("20123456789") : await controller.ConsultarDni("12345678");
        Assert.Equal(503, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task CaidaDelProveedor_PermiteDistinguirIndisponibilidad()
    {
        var controller = Crear(() => throw new HttpRequestException("upstream unavailable"));
        Assert.Equal(503, Assert.IsType<ObjectResult>(await controller.ConsultarDni("12345678")).StatusCode);
    }

    [Fact]
    public async Task SinCredencial_NoSeEnviaDniAlProveedor()
    {
        var called = false;
        var controller = Crear(() => { called = true; return new HttpResponseMessage(HttpStatusCode.OK); }, "");
        Assert.Equal(503, Assert.IsType<ObjectResult>(await controller.ConsultarDni("12345678")).StatusCode);
        Assert.False(called);
    }
}
