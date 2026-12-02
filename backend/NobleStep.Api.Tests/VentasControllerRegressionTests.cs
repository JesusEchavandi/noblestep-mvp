using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NobleStep.Api.Controllers;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Models;

namespace NobleStep.Api.Tests;

public class VentasControllerRegressionTests
{
    [Theory]
    [InlineData(4, 4, 200, false)]
    [InlineData(1, 1, 49, false)]
    [InlineData(1, 1, 60, true)]
    public async Task CrearVenta_ValidaStockEImporteRecibido(
        int primeraCantidad, int segundaCantidad, int recibido, bool aceptada)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        await using var db = new AppDbContext(options);
        var producto = new Producto
        {
            Id = 100,
            Stock = 5,
            Precio = 25,
            Variantes = { new VarianteProducto { Id = 100, Talla = "40", Stock = 5 } }
        };
        db.Productos.Add(producto);
        db.Clientes.Add(new Cliente { Id = 100, NombreCompleto = "Cliente de prueba" });
        await db.SaveChangesAsync();

        var controller = new VentasController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        new[] { new Claim(ClaimTypes.NameIdentifier, "1") }, "Test"))
                }
            }
        };

        var resultado = await controller.CrearVenta(new CrearVentaDto
        {
            ClienteId = 100,
            MetodoPago = "Efectivo",
            MontoRecibido = recibido,
            Detalles = new()
            {
                new() { ProductoId = 100, VarianteId = 100, Cantidad = primeraCantidad },
                new() { ProductoId = 100, VarianteId = 100, Cantidad = segundaCantidad }
            }
        });

        if (aceptada)
        {
            Assert.IsType<CreatedAtActionResult>(resultado.Result);
            var venta = await db.Ventas.SingleAsync();
            Assert.Equal(50m, venta.Total);
            Assert.Equal(60m, venta.MontoRecibido);
            Assert.Equal(10m, venta.Vuelto);
            Assert.Equal(3, producto.Stock);
            return;
        }

        Assert.IsType<BadRequestObjectResult>(resultado.Result);
        Assert.Equal(5, producto.Stock);
        Assert.Empty(await db.Ventas.ToListAsync());
    }
}
