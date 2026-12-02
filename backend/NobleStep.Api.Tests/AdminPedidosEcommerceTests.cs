using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NobleStep.Api.Controllers;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Services;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public class AdminPedidosEcommerceTests
{
    [Theory]
    [InlineData(EstadoPedido.Pendiente, EstadoPago.Pendiente, EstadoPedido.Enviado, null)]
    [InlineData(EstadoPedido.Enviado, EstadoPago.Pagado, null, EstadoPago.Pendiente)]
    public async Task CambiarEstado_RechazaDespachoSinPago(
        string estadoInicial, string pagoInicial, string? nuevoEstado, string? nuevoPago)
    {
        await using var db = TestDbContextFactory.Create();
        var pedido = new Models.Pedido { EstadoPedido = estadoInicial, EstadoPago = pagoInicial };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();
        var correo = new Mock<IServicioCorreo>(MockBehavior.Strict);
        var controller = new AdminPedidosEcommerceController(
            db, NullLogger<AdminPedidosEcommerceController>.Instance, correo.Object);

        var resultado = await controller.ActualizarEstadoPedido(pedido.Id, new ActualizarEstadoPedidoDto
        {
            EstadoPedido = nuevoEstado ?? string.Empty,
            EstadoPago = nuevoPago
        });

        Assert.IsType<ConflictObjectResult>(resultado);
        Assert.Equal(estadoInicial, pedido.EstadoPedido);
        Assert.Equal(pagoInicial, pedido.EstadoPago);
        correo.VerifyNoOtherCalls();
    }
}
