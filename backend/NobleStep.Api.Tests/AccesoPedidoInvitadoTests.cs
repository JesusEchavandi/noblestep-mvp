using Microsoft.AspNetCore.DataProtection;
using NobleStep.Api.Services;

namespace NobleStep.Api.Tests;

public class AccesoPedidoInvitadoTests
{
    [Fact]
    public void Validar_ConservaElPedidoYRechazaUnAccesoVencidoOInvalido()
    {
        var llaves = new EphemeralDataProtectionProvider();
        var acceso = new AccesoPedidoInvitado(llaves);

        Assert.True(acceso.Validar(acceso.Crear(42), out var pedidoId));
        Assert.Equal(42, pedidoId);

        var protector = llaves.CreateProtector("NobleStep.PedidoInvitado.Comprobantes.v1").ToTimeLimitedDataProtector();
        var vencido = protector.Protect("42", DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.False(acceso.Validar(vencido, out _));
        Assert.False(acceso.Validar("inválido", out _));
    }
}
