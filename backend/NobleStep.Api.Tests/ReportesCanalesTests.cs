using Microsoft.AspNetCore.Mvc;
using NobleStep.Api.Controllers;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public class ReportesCanalesTests
{
    [Theory]
    [InlineData(0, null, 30d, 0)]
    [InlineData(5, null, null, 5)]
    [InlineData(5, 20, 23.333333, 0)]
    public void Recepcion_ConservaDesconocidosYPonderaElCosto(int existentes, int? previo,
        double? esperado, int unidadesSinCosto)
    {
        var calculado = CostosInventario.PromediarRecepcion(existentes, previo, existentes == 0 ? 3 : 2,
            existentes == 0 ? 30m : 31.6666655m);
        if (unidadesSinCosto > 0)
            Assert.Null(calculado);
        else
            Assert.Equal((decimal?)esperado, calculado);
    }

    [Fact]
    public async Task Ventas_UsaLaFechaEntregaYSeparaConciliacionDeCobros()
    {
        await using var db = TestDbContextFactory.Create();
        var fecha = new DateTime(2026, 4, 1, 12, 0, 0);
        var entregado = new Models.Pedido
        {
            NumeroPedido = "WEB-1", EstadoPedido = EstadoPedido.Entregado, EstadoPago = EstadoPago.Pagado,
            FechaEntregado = fecha, FechaPedido = fecha.AddDays(-2), Total = 110, CostoEnvio = 10
        };
        var pendiente = new Models.Pedido
        {
            NumeroPedido = "WEB-2", EstadoPedido = EstadoPedido.EnProceso, EstadoPago = EstadoPago.Pagado,
            FechaPedido = fecha, Total = 80
        };
        var reembolsado = new Models.Pedido
        {
            NumeroPedido = "WEB-3", EstadoPedido = EstadoPedido.Cancelado, EstadoPago = EstadoPago.Reembolsado,
            FechaPedido = fecha, Total = 70
        };
        db.Pedidos.AddRange(entregado, pendiente, reembolsado);
        await db.SaveChangesAsync();
        db.MovimientosPagoPedido.AddRange(
            new Models.MovimientoPagoPedido { PedidoId = pendiente.Id, Tipo = "Cobro", Importe = 80, CreadoUtc = fecha.AddHours(5) },
            new Models.MovimientoPagoPedido { PedidoId = reembolsado.Id, Tipo = "Reembolso", Importe = 70, CreadoUtc = fecha.AddHours(5) });
        await db.SaveChangesAsync();

        var resultado = await new ReportesController(db).GetReporteVentas(fecha.Date, fecha.Date);
        var reporte = Assert.IsType<ReporteVentasDto>(Assert.IsType<OkObjectResult>(resultado.Result).Value);
        Assert.Equal(110m, reporte.TotalVentas);
        Assert.Equal(10m, reporte.TotalEnvio);
        Assert.Equal(80m, reporte.CobrosWeb);
        Assert.Equal(80m, reporte.CobrosWebPendientesDeEntrega);
        Assert.Equal(70m, reporte.ReembolsosWeb);
        Assert.Equal("Web", Assert.Single(reporte.Items).Canal);
    }
}
