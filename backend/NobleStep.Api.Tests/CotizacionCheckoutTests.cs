using Microsoft.AspNetCore.DataProtection;
using NobleStep.Api.DTOs;
using NobleStep.Api.Services;

namespace NobleStep.Api.Tests;

public class CotizacionCheckoutTests
{
    [Fact]
    public void Cotizacion_VinculaZonaLineasYTotal()
    {
        var cotizaciones = new CotizacionCheckout(new EphemeralDataProtectionProvider());
        var items = new[] { new ItemPedidoDto { ProductoId = 5, VarianteId = 2, Cantidad = 2 } };
        var cotizacion = cotizaciones.Crear(1, items, 74m);

        Assert.True(cotizaciones.EsValida(cotizacion.Id, 1, items, 74m));
        Assert.False(cotizaciones.EsValida(cotizacion.Id, 2, items, 74m));
        Assert.False(cotizaciones.EsValida(cotizacion.Id, 1, items, 75m));
        Assert.False(cotizaciones.EsValida("cotizacion-invalida", 1, items, 74m));
        items[0].Cantidad = 3;
        Assert.False(cotizaciones.EsValida(cotizacion.Id, 1, items, 74m));
    }
}
