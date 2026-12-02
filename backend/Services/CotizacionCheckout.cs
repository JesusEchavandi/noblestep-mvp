using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using NobleStep.Api.DTOs;

namespace NobleStep.Api.Services;

public sealed class CotizacionCheckout(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("NobleStep.Checkout.Cotizacion.v1");

    public (string Id, DateTime VenceUtc) Crear(int zonaId, IEnumerable<ItemPedidoDto> items, decimal total)
    {
        var datos = new Datos(zonaId, Huella(items), total, DateTime.UtcNow.AddMinutes(15));
        return (_protector.Protect(JsonSerializer.Serialize(datos)), datos.VenceUtc);
    }

    public bool EsValida(string? id, int zonaId, IEnumerable<ItemPedidoDto> items, decimal total)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 2048) return false;
        try
        {
            var datos = JsonSerializer.Deserialize<Datos>(_protector.Unprotect(id));
            return datos != null && datos.VenceUtc > DateTime.UtcNow && datos.ZonaId == zonaId
                && datos.Total == total && datos.Huella == Huella(items);
        }
        catch (CryptographicException) { return false; }
        catch (JsonException) { return false; }
    }

    private static string Huella(IEnumerable<ItemPedidoDto> items)
    {
        var lineas = items.GroupBy(i => (i.ProductoId, i.VarianteId))
            .OrderBy(g => g.Key.ProductoId).ThenBy(g => g.Key.VarianteId)
            .Select(g => new { g.Key.ProductoId, g.Key.VarianteId, Cantidad = g.Sum(i => (long)i.Cantidad) });
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(lineas)));
    }

    private sealed record Datos(int ZonaId, string Huella, decimal Total, DateTime VenceUtc);
}
