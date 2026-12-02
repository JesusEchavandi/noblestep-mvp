using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Models;
using NobleStep.Api.Tests.Helpers;
using NobleStep.Application.Inventory;
using NobleStep.Infrastructure.Inventory;
namespace NobleStep.Api.Tests;
public class InventoryAdjustmentTests
{
    [Fact]
    public async Task PhysicalCount_PreservesReservationsAndReplayDoesNotDuplicateMovement()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var product = await db.Productos.Include(x => x.Variantes).FirstAsync();
        product.Variantes.Clear();
        var variant = new VarianteProducto { ProductoId = product.Id, Producto = product, Talla = "42", Stock = 5 };
        product.Variantes.Add(variant); product.Stock = 5;
        await db.SaveChangesAsync();
        var order = new NobleStep.Api.Models.Pedido { EstadoReserva = "Activa", DetallesPedido = new List<DetallePedido> {
            new() { ProductoId = product.Id, VarianteId = variant.Id, Cantidad = 2 } } };
        db.Pedidos.Add(order); await db.SaveChangesAsync();
        var command = new AdjustmentRequest(product.Id, variant.Id, 9, 5, "Conteo presencial", 1, Guid.NewGuid().ToString());
        var useCase = new AdjustInventory(new EfInventoryAdjustments(db));
        var result = await useCase.ExecuteAsync(command);
        Assert.Equal("ok", result.Code); Assert.Equal(7, result.NewAvailable); Assert.Equal(2, result.Reserved);
        Assert.Equal(result, await useCase.ExecuteAsync(command));
        Assert.Equal("idempotency_conflict", (await useCase.ExecuteAsync(command with { PhysicalCount = 10 })).Code);
        Assert.Single(db.MovimientosInventario); Assert.Single(db.AjustesInventario);
        Assert.Equal("reserved_conflict", (await useCase.ExecuteAsync(command with { PhysicalCount = 1, ExpectedAvailable = 7, Key = Guid.NewGuid().ToString() })).Code);
        Assert.Equal(7, variant.Stock);
    }
    [Fact]
    public async Task StaleCountOrMissingReason_CannotOverwriteStock()
    {
        using var db = TestDbContextFactory.CreateWithSeedData();
        var product = await db.Productos.FirstAsync();
        var variant = new VarianteProducto { ProductoId = product.Id, Talla = "43", Stock = 5 };
        db.VariantesProducto.Add(variant); await db.SaveChangesAsync();
        var useCase = new AdjustInventory(new EfInventoryAdjustments(db));
        var command = new AdjustmentRequest(product.Id, variant.Id, 10, 4, "Conteo", 1, Guid.NewGuid().ToString());
        Assert.Equal("stock_conflict", (await useCase.ExecuteAsync(command)).Code);
        Assert.Equal("invalid_input", (await useCase.ExecuteAsync(command with { Reason = " " })).Code);
        Assert.Equal(5, variant.Stock); Assert.Empty(db.MovimientosInventario);
    }
}
