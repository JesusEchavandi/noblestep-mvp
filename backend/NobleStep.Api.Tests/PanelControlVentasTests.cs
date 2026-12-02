using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NobleStep.Api.Controllers;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public class PanelControlVentasTests
{
    [Fact]
    public async Task Dashboard_CuentaSoloVentasYEntregasPagadas()
    {
        await using var db = TestDbContextFactory.Create();
        var hoy = DateTimeHelper.GetPeruDateTime().Date;
        db.Ventas.Add(new Models.Venta { Total = 50m, FechaVenta = hoy });
        db.Pedidos.AddRange(
            Pedido(EstadoPedido.Entregado, EstadoPago.Pagado, 80m),
            Pedido(EstadoPedido.Entregado, EstadoPago.Pagado, 80m),
            Pedido(EstadoPedido.Enviado, EstadoPago.Pagado, 125m),
            Pedido(EstadoPedido.Entregado, EstadoPago.Reembolsado, 300m),
            Pedido(EstadoPedido.Entregado, EstadoPago.Pendiente, 90m));
        await db.SaveChangesAsync();
        var controller = new PanelControlController(db, NullLogger<PanelControlController>.Instance);

        var resultado = await controller.GetMetricasPanel();
        var metricas = Assert.IsType<MetricasPanelDto>(Assert.IsType<OkObjectResult>(resultado.Result).Value);
        Assert.Equal(210m, metricas.TotalVentas);
        Assert.Equal(3, metricas.CantidadTotalVentas);
        Assert.Equal(210m, metricas.VentasHoy);

        var respuestaGrafico = await controller.GetDatosGraficoVentas();
        var grafico = Assert.IsType<DatosGraficoVentasDto>(Assert.IsType<OkObjectResult>(respuestaGrafico.Result).Value);
        Assert.Equal(3, grafico.Ultimos7Dias.Last().Cantidad);
        Assert.Equal(210m, grafico.Ultimos7Dias.Last().Total);

        Models.Pedido Pedido(string estado, string pago, decimal total) => new()
        {
            NumeroPedido = Guid.NewGuid().ToString(),
            EstadoPedido = estado,
            EstadoPago = pago,
            Total = total,
            FechaEntregado = hoy
        };
    }
}
