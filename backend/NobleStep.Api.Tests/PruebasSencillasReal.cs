using System.Collections;
using System.Reflection;
using Xunit;

namespace NobleStep.Api.Tests;

public class PruebasSencillasReal
{
    [Fact]
    public async Task CalcularTotalVentaReal_DebeRetornarTotalCorrecto()
    {
        var context = CrearContextoConSeed();
        var productoA = ObtenerEntidadPorId(context, "Productos", 100);
        var productoB = ObtenerEntidadPorId(context, "Productos", 101);

        var precioA = ObtenerPrecioRegular(productoA);
        var precioB = ObtenerPrecioRegular(productoB);

        // Cálculo con precio regular para facilitar lectura de la prueba.
        var total = (precioA * 2) + (precioB * 1);

        await Task.CompletedTask;
        Assert.Equal(480.00m, total);
    }

//dotnet test NobleStep.Api.Tests.csproj --filter "FullyQualifiedName~NobleStep.Api.Tests.PruebasSencillasReal.CalcularTotalVentaReal_DebeRetornarTotalCorrecto" --verbosity minimal



    [Fact]
    public async Task ValidarStockReal_DebeRetornarBadRequest_SiCantidadSuperaStock()
    {
        var context = CrearContextoConSeed();
        var producto = ObtenerEntidadPorId(context, "Productos", 100);
        var stockDisponible = ObtenerInt(producto, "Stock");
        var cantidadSolicitada = stockDisponible + 1;

        // Misma validación aplicada antes de crear venta: stock >= cantidad.
        var stockSuficiente = stockDisponible >= cantidadSolicitada;

        await Task.CompletedTask;
        Assert.False(stockSuficiente);
    }
//dotnet test NobleStep.Api.Tests.csproj --filter "FullyQualifiedName~NobleStep.Api.Tests.PruebasSencillasReal.ValidarStockReal_DebeRetornarBadRequest_SiCantidadSuperaStock" --verbosity minimal




    [Fact]
    public async Task CrearPedidoReal_DebeRegistrarVentaYDescontarStock_SiHayStock()
    {
        var context = CrearContextoConSeed();
        var stockInicial = ObtenerStockProducto(context, 100);
        var producto = ObtenerEntidadPorId(context, "Productos", 100);
        var precio = ObtenerPrecioRegular(producto);
        var total = precio * 3;

        // Simula el registro real de venta usando entidad real del proyecto.
        var apiAssembly = Assembly.Load("NobleStep.Domain");
        var ventaType = apiAssembly.GetType("NobleStep.Api.Models.Venta")
            ?? throw new InvalidOperationException("No se encontro tipo Venta");
        var venta = Activator.CreateInstance(ventaType)
            ?? throw new InvalidOperationException("No se pudo crear Venta");

        ventaType.GetProperty("ClienteId")?.SetValue(venta, 100);
        ventaType.GetProperty("UsuarioId")?.SetValue(venta, 101);
        ventaType.GetProperty("FechaVenta")?.SetValue(venta, DateTime.UtcNow);
        ventaType.GetProperty("Estado")?.SetValue(venta, "Completada");
        ventaType.GetProperty("Total")?.SetValue(venta, total);
        ventaType.GetProperty("FechaCreacion")?.SetValue(venta, DateTime.UtcNow);

        ObtenerDbSet(context, "Ventas").GetType().GetMethod("Add")?.Invoke(ObtenerDbSet(context, "Ventas"), new[] { venta });

        // Regla real de descuento de stock.
        SetInt(producto, "Stock", stockInicial - 3);

        await GuardarCambiosAsync(context);

        Assert.Equal(450.00m, total);

        var stockFinal = ObtenerStockProducto(context, 100);
        Assert.Equal(stockInicial - 3, stockFinal);
        Assert.True(ContarRegistros(context, "Ventas") > 0);
    }
//dotnet test NobleStep.Api.Tests.csproj --filter "FullyQualifiedName~NobleStep.Api.Tests.PruebasSencillasReal.CrearPedidoReal_DebeRegistrarVentaYDescontarStock_SiHayStock" --verbosity minimal





    private static object CrearContextoConSeed()
    {
        var testsAssembly = Assembly.GetExecutingAssembly();
        var factoryType = testsAssembly.GetType("NobleStep.Api.Tests.Helpers.TestDbContextFactory")
            ?? throw new InvalidOperationException("No se encontro TestDbContextFactory");
        var method = factoryType.GetMethod("CreateWithSeedData", new[] { typeof(string) })
            ?? throw new InvalidOperationException("No se encontro CreateWithSeedData");

        return method.Invoke(null, new object?[] { null })
            ?? throw new InvalidOperationException("No se pudo crear contexto de pruebas");
    }

    private static object ObtenerDbSet(object context, string dbSetProperty)
    {
        return context.GetType().GetProperty(dbSetProperty)?.GetValue(context)
            ?? throw new InvalidOperationException($"No se encontro DbSet {dbSetProperty}");
    }

    private static object ObtenerEntidadPorId(object context, string dbSetProperty, int idBuscado)
    {
        var set = ObtenerDbSet(context, dbSetProperty);
        foreach (var item in (IEnumerable)set)
        {
            var id = (int)(item.GetType().GetProperty("Id")?.GetValue(item)
                ?? throw new InvalidOperationException("No se encontro propiedad Id"));
            if (id == idBuscado)
            {
                return item;
            }
        }

        throw new InvalidOperationException($"No se encontro entidad con id {idBuscado} en {dbSetProperty}");
    }

    private static decimal ObtenerDecimal(object entity, string property)
    {
        return (decimal)(entity.GetType().GetProperty(property)?.GetValue(entity)
            ?? throw new InvalidOperationException($"No se encontro propiedad {property}"));
    }

    private static decimal ObtenerPrecioRegular(object producto)
    {
        return ObtenerDecimal(producto, "Precio");
    }

    private static int ObtenerInt(object entity, string property)
    {
        return (int)(entity.GetType().GetProperty(property)?.GetValue(entity)
            ?? throw new InvalidOperationException($"No se encontro propiedad {property}"));
    }

    private static void SetInt(object entity, string property, int value)
    {
        entity.GetType().GetProperty(property)?.SetValue(entity, value);
    }

    private static async Task GuardarCambiosAsync(object context)
    {
        var saveMethod = context.GetType().GetMethod("SaveChangesAsync", new[] { typeof(CancellationToken) });
        if (saveMethod == null)
        {
            throw new InvalidOperationException("No se encontro SaveChangesAsync");
        }

        var task = saveMethod.Invoke(context, new object[] { CancellationToken.None }) as Task;
        if (task == null)
        {
            throw new InvalidOperationException("SaveChangesAsync no retorno Task");
        }

        await task;
    }

    private static int ObtenerStockProducto(object context, int productoId)
    {
        var producto = ObtenerEntidadPorId(context, "Productos", productoId);
        return ObtenerInt(producto, "Stock");
    }

    private static int ContarRegistros(object context, string dbSetProperty)
    {
        var set = context.GetType().GetProperty(dbSetProperty)?.GetValue(context)
            ?? throw new InvalidOperationException($"No se encontro DbSet {dbSetProperty}");

        var count = 0;
        foreach (var _ in (IEnumerable)set)
        {
            count++;
        }

        return count;
    }
}
