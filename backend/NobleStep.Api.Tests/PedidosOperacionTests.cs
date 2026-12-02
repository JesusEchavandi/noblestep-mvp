using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NobleStep.Api.Controllers;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;
using NobleStep.Api.Services;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public class PedidosOperacionTests
{
    [Fact]
    public async Task ConfirmacionContraentrega_ExigeFecha_PreservaReservaAlRechazar_YEncolaAlConfirmar()
    {
        await using var db = TestDbContextFactory.Create();
        var order = new NobleStep.Api.Models.Pedido { MetodoPago = "efectivo" };
        ReservasPedido.Iniciar(order, DateTime.UtcNow);
        db.Add(order); await db.SaveChangesAsync();
        var old = order.ReservaHastaUtc;
        var controller = new AdminPedidosEcommerceController(db, NullLogger<AdminPedidosEcommerceController>.Instance, Mock.Of<IServicioCorreo>());
        Assert.IsType<BadRequestObjectResult>(await controller.ActualizarEstadoPedido(order.Id, new() { EstadoPedido = EstadoPedido.Confirmado }));
        Assert.Equal(old, order.ReservaHastaUtc);
        var date = DateTimeOffset.UtcNow.AddDays(2);
        Assert.IsType<OkObjectResult>(await controller.ActualizarEstadoPedido(order.Id, new() { EstadoPedido = EstadoPedido.Confirmado, DespachoProgramado = date }));
        Assert.Equal(date.UtcDateTime, order.DespachoProgramadoUtc);
        Assert.Equal(date.UtcDateTime.AddHours(24), order.ReservaHastaUtc);
        Assert.Single(db.NotificacionesPedido);
        Assert.IsType<ConflictObjectResult>(await controller.ActualizarEstadoPedido(order.Id, new() { EstadoPedido = EstadoPedido.Enviado }));
        Assert.IsType<OkObjectResult>(await controller.ActualizarEstadoPedido(order.Id, new() { EstadoPedido = EstadoPedido.EnPreparacion }));
        Assert.Equal(2, db.NotificacionesPedido.Count());
    }

    [Fact]
    public async Task Reintento_SoloAgotados_ConAuditoria_YNoRepiteOperacionComercial()
    {
        await using var db = TestDbContextFactory.Create();
        var order = new NobleStep.Api.Models.Pedido(); db.Add(order); await db.SaveChangesAsync();
        NotificacionesPedido.Encolar(db, order, true); await db.SaveChangesAsync();
        var notification = db.NotificacionesPedido.Single();
        var controller = new NotificacionesPedidoController(db);
        Assert.IsType<ConflictObjectResult>(await controller.Reintentar(notification.Id, default));
        notification.AgotadaUtc = DateTime.UtcNow; notification.Intentos = 6; await db.SaveChangesAsync();
        Assert.IsType<NoContentResult>(await controller.Reintentar(notification.Id, default));
        Assert.Null(notification.AgotadaUtc); Assert.Equal(0, notification.Intentos);
        Assert.Single(db.Pedidos); Assert.Single(db.NotificacionesPedido); Assert.Single(db.AuditLogs);
    }
}
