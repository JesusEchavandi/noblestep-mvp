using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Helpers;
using NobleStep.Api.Services;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public class ReservasPedidoTests
{
    [Theory]
    [InlineData(EstadoPedido.Cancelado, 5, "Liberada")]
    [InlineData(EstadoPedido.Vencido, 5, "Liberada")]
    [InlineData(EstadoPedido.Enviado, 3, "Consumida")]
    public async Task CambiarEstado_AplicaInventarioSoloUnaVez(
        string destino, int stockEsperado, string estadoReserva)
    {
        await using var db = TestDbContextFactory.Create();
        var producto = new Models.Producto { Stock = 3 };
        var variante = new Models.VarianteProducto { Producto = producto, Stock = 3 };
        db.AddRange(producto, variante);
        await db.SaveChangesAsync();
        var pedido = new Models.Pedido
        {
            NumeroPedido = "ORD-PRUEBA",
            EstadoPedido = EstadoPedido.Pendiente,
            EstadoPago = EstadoPago.Pendiente,
            MetodoPago = "transfer",
            DetallesPedido = [new() { ProductoId = producto.Id, VarianteId = variante.Id, Cantidad = 2 }]
        };
        ReservasPedido.Iniciar(pedido, DateTime.UtcNow);
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();

        await ReservasPedido.CambiarEstadoAsync(db, pedido, destino, 8);
        await db.SaveChangesAsync();
        await ReservasPedido.CambiarEstadoAsync(db, pedido, destino, 8);
        await db.SaveChangesAsync();

        Assert.Equal(stockEsperado, producto.Stock);
        Assert.Equal(stockEsperado, variante.Stock);
        Assert.Equal(estadoReserva, pedido.EstadoReserva);
        Assert.Null(pedido.ReservaHastaUtc);
        var movimiento = await db.MovimientosInventario.SingleAsync();
        Assert.Equal(-2, movimiento.CambioReservado);
        Assert.Equal(stockEsperado - 3, movimiento.CambioDisponible);
        Assert.Equal(8, movimiento.UsuarioId);
    }

    [Fact]
    public async Task CancelarPedidoHistorico_NoReponeStockInferido()
    {
        await using var db = TestDbContextFactory.Create();
        var pedido = new Models.Pedido { EstadoPedido = EstadoPedido.Pendiente };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();

        await ReservasPedido.CambiarEstadoAsync(db, pedido, EstadoPedido.Cancelado, 8);
        await db.SaveChangesAsync();

        Assert.Equal(EstadoPedido.Cancelado, pedido.EstadoPedido);
        Assert.Null(pedido.EstadoReserva);
        Assert.Empty(db.MovimientosInventario);
    }
}
