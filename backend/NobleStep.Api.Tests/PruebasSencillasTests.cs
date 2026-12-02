using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NobleStep.Api.Tests;

public class PruebasSencillasTests
{
    [Fact]
    public void CalcularTotalCarrito_DebeRetornarTotalCorrecto()
    {
        // Arrange
        var carrito = new List<ItemCarrito>
        {
            new() { ProductoId = 1, Precio = 50m, Cantidad = 2 },
            new() { ProductoId = 2, Precio = 80m, Cantidad = 1 }
        };

        var service = new CarritoService();

        // Act
        var total = service.CalcularTotal(carrito);

        // Assert
        Assert.Equal(180m, total);
    }

    //dotnet test NobleStep.Api.Tests.csproj --filter "FullyQualifiedName~NobleStep.Api.Tests.PruebasSencillasTests.CalcularTotalCarrito_DebeRetornarTotalCorrecto" --verbosity minimal

    [Fact]
    public void ValidarStock_DebeRetornarFalse_SiCantidadSuperaStock()
    {
        // Arrange
        var service = new InventarioService();
        const int stockDisponible = 3;
        const int cantidadSolicitada = 5;

        // Act
        var resultado = service.ValidarStock(stockDisponible, cantidadSolicitada);

        // Assert
        Assert.False(resultado);
    }
        //dotnet test NobleStep.Api.Tests.csproj --filter "FullyQualifiedName~NobleStep.Api.Tests.PruebasSencillasTests.ValidarStock_DebeRetornarFalse_SiCantidadSuperaStock" --verbosity minimal



    [Fact]
    public void CrearPedido_DebeRegistrarPedidoCorrectamente_SiHayStockYTotalEsValido()
    {
        // Arrange
        var carrito = new List<ItemCarrito>
        {
            new() { ProductoId = 1, Precio = 50m, Cantidad = 2 }
        };

        var inventario = new FakeInventarioRepository();
        inventario.Stock[1] = 5;

        var carritoService = new CarritoService();
        var inventarioService = new InventarioService();
        var pedidoService = new PedidoService(carritoService, inventarioService, inventario);

        // Act
        var pedido = pedidoService.CrearPedido(carrito);

        // Assert
        Assert.NotNull(pedido);
        Assert.Equal(100m, pedido.Total);
        Assert.Equal(3, inventario.Stock[1]); // 5 - 2 = 3
    }

    //dotnet test NobleStep.Api.Tests.csproj --filter "FullyQualifiedName~NobleStep.Api.Tests.PruebasSencillasTests.CrearPedido_DebeRegistrarPedidoCorrectamente_SiHayStockYTotalEsValido" --verbosity minimal


}

public class ItemCarrito
{
    public int ProductoId { get; set; }
    public decimal Precio { get; set; }
    public int Cantidad { get; set; }
}

public class CarritoService
{
    public decimal CalcularTotal(List<ItemCarrito> items)
    {
        return items.Sum(x => x.Precio * x.Cantidad);
    }
}

public class InventarioService
{
    public bool ValidarStock(int stockDisponible, int cantidadSolicitada)
    {
        return cantidadSolicitada <= stockDisponible;
    }
}

public class PedidoService
{
    private readonly CarritoService _carritoService;
    private readonly InventarioService _inventarioService;
    private readonly FakeInventarioRepository _inventarioRepository;

    public PedidoService(
        CarritoService carritoService,
        InventarioService inventarioService,
        FakeInventarioRepository inventarioRepository)
    {
        _carritoService = carritoService;
        _inventarioService = inventarioService;
        _inventarioRepository = inventarioRepository;
    }

    public Pedido CrearPedido(List<ItemCarrito> carrito)
    {
        foreach (var item in carrito)
        {
            int stockActual = _inventarioRepository.ObtenerStock(item.ProductoId);

            if (!_inventarioService.ValidarStock(stockActual, item.Cantidad))
            {
                throw new InvalidOperationException("Stock insuficiente");
            }
        }

        var total = _carritoService.CalcularTotal(carrito);

        foreach (var item in carrito)
        {
            _inventarioRepository.Stock[item.ProductoId] -= item.Cantidad;
        }

        return new Pedido
        {
            Total = total
        };
    }
}

public class Pedido
{
    public decimal Total { get; set; }
}

public class FakeInventarioRepository
{
    public Dictionary<int, int> Stock { get; set; } = new();

    public int ObtenerStock(int productoId)
    {
        return Stock.TryGetValue(productoId, out var stock) ? stock : 0;
    }
}
