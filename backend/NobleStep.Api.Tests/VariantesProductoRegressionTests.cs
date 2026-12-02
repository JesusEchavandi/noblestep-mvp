using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NobleStep.Api.Controllers;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public class VariantesProductoRegressionTests
{
    [Fact]
    public async Task AjustarTalla_RecalculaTotalConTallasActivas()
    {
        await using var db = TestDbContextFactory.Create();
        var producto = new Models.Producto
        {
            Stock = 7,
            Variantes =
            {
                new() { Talla = "39", Stock = 5 },
                new() { Talla = "40", Stock = 2 },
                new() { Talla = "41", Stock = 4, Activo = false }
            }
        };
        db.Productos.Add(producto);
        await db.SaveChangesAsync();
        var variante = producto.Variantes.Single(v => v.Talla == "39");
        var controller = new VariantesProductoController(
            db, NullLogger<VariantesProductoController>.Instance);

        var result = await controller.ActualizarStock(producto.Id, variante.Id, new() { Stock = 3 });

        Assert.IsType<OkObjectResult>(result);
        db.ChangeTracker.Clear();
        Assert.Equal(5, (await db.Productos.SingleAsync(p => p.Id == producto.Id)).Stock);
        Assert.Equal(3, (await db.VariantesProducto.SingleAsync(v => v.Id == variante.Id)).Stock);
    }

    [Fact]
    public async Task CrearVenta_SinVariante_EsRechazadaAunqueNoExistanVariantes()
    {
        var options = new DbContextOptionsBuilder<Data.AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        await using var db = new Data.AppDbContext(options);
        db.Productos.Add(new Models.Producto { Id = 200, Stock = 10, Precio = 50 });
        db.Clientes.Add(new Models.Cliente { Id = 200, NombreCompleto = "Cliente" });
        await db.SaveChangesAsync();

        var controller = new VentasController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                        new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "1") }, "Test"))
                }
            }
        };

        var result = await controller.CrearVenta(new DTOs.CrearVentaDto
        {
            ClienteId = 200,
            Detalles = new() { new() { ProductoId = 200, Cantidad = 1 } }
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }
}
