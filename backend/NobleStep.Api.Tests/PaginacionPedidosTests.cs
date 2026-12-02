using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NobleStep.Api.Controllers;
using NobleStep.Api.DTOs;
using NobleStep.Api.Services;
using NobleStep.Api.Tests.Helpers;
namespace NobleStep.Api.Tests;
public class PaginacionPedidosTests
{
    [Fact]
    public async Task PaidOrderAlert_UsesActualCollectionTime_AndStopsOncePreparationStarts()
    {
        using var db = TestDbContextFactory.Create();
        var cases = new[] { ("Confirmado", -49, true), ("Pendiente", -47, false), ("EnPreparacion", -49, false) };
        foreach (var (status, hours, _) in cases)
        {
            var order = new NobleStep.Api.Models.Pedido { NumeroPedido = status, EstadoPedido = status, EstadoPago = "Pagado" };
            db.Pedidos.Add(order); await db.SaveChangesAsync();
            db.MovimientosPagoPedido.Add(new NobleStep.Api.Models.MovimientoPagoPedido { PedidoId = order.Id, Tipo = "Cobro", CreadoUtc = DateTime.UtcNow.AddHours(hours) });
        }
        await db.SaveChangesAsync();
        var controller = new AdminPedidosEcommerceController(db, NullLogger<AdminPedidosEcommerceController>.Instance, Mock.Of<IServicioCorreo>());
        var result = Assert.IsType<List<RespuestaPedidoDto>>(Assert.IsType<OkObjectResult>((await controller.GetTodosPedidos()).Result).Value);
        foreach (var (status, _, expected) in cases)
            Assert.Equal(expected, result.Single(p => p.NumeroPedido == status).AlertaPagoSinPreparar);
    }

    [Fact]
    public async Task Pagination_IsAppliedBeforeMaterialization_AndKeepsTotalOfFilter()
    {
        using var db = TestDbContextFactory.Create();
        for (var i = 0; i < 5; i++) db.Pedidos.Add(new NobleStep.Api.Models.Pedido {
            NumeroPedido = "PAGE-" + i, FechaPedido = new DateTime(2026,1,1).AddMinutes(i), EstadoPedido = i == 0 ? "Cancelado" : "Pendiente" });
        await db.SaveChangesAsync();
        var controller = new AdminPedidosEcommerceController(db, NullLogger<AdminPedidosEcommerceController>.Instance, Mock.Of<IServicioCorreo>()) {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var page = Assert.IsType<List<RespuestaPedidoDto>>(Assert.IsType<OkObjectResult>((await controller.GetTodosPedidos(status:"Pendiente", pageNumber:2, pageSize:2)).Result).Value);
        Assert.Equal(new[] { "PAGE-2", "PAGE-1" }, page.Select(x => x.NumeroPedido));
        Assert.Equal("4", controller.Response.Headers["X-Total-Count"].ToString());
        Assert.Equal("2", controller.Response.Headers["X-Page"].ToString());
        Assert.Empty(Assert.IsType<List<RespuestaPedidoDto>>(Assert.IsType<OkObjectResult>((await controller.GetTodosPedidos(pageNumber:100,pageSize:2)).Result).Value));
    }
}
