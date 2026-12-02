using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Models;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
public sealed class EnviosController(AppDbContext db, IWebHostEnvironment entorno, IConfiguration configuracion, CotizacionCheckout cotizaciones) : ControllerBase
{
    [HttpGet("api/shipping/zones")]
    [EnableRateLimiting("catalog")]
    public async Task<IActionResult> Zonas(CancellationToken ct)
    {
        var zonas = await db.ZonasEnvio.AsNoTracking().Where(z => z.Activa).OrderBy(z => z.Ciudad)
            .ThenBy(z => z.Distrito).ToListAsync(ct);
        var zonaObligatoria = entorno.IsProduction() || zonas.Count > 0 || await db.ZonasEnvio.AnyAsync(ct);
        var yape = configuracion["Checkout:YapeTelefono"];
        var transferencia = configuracion["Checkout:TransferenciaCuenta"];
        return Ok(new
        {
            zonas, zonaObligatoria, yape, transferencia,
            yapeHabilitado = entorno.IsDevelopment() || !string.IsNullOrWhiteSpace(yape),
            transferenciaHabilitada = entorno.IsDevelopment() || !string.IsNullOrWhiteSpace(transferencia)
        });
    }

    [HttpGet("api/admin/shipping/zones")]
    [Authorize(Roles = "Administrador")]
    public Task<List<ZonaEnvio>> ZonasAdmin(CancellationToken ct) =>
        db.ZonasEnvio.AsNoTracking().OrderBy(z => z.Id).ToListAsync(ct);

    [HttpPut("api/admin/shipping/zones/{codigo}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> ConfigurarZona(string codigo, DatosZonaEnvio zona, CancellationToken ct)
    {
        if (codigo.Length != 6 || codigo.Any(c => c is < '0' or > '9') ||
            string.IsNullOrWhiteSpace(zona.Ciudad) || string.IsNullOrWhiteSpace(zona.Distrito) ||
            decimal.Round(zona.Tarifa, 2) != zona.Tarifa)
            return BadRequest(new { message = "Indica un código de distrito de seis dígitos y una tarifa con hasta dos decimales." });

        var destino = await db.ZonasEnvio.SingleOrDefaultAsync(z => z.CodigoDistrito == codigo, ct);
        if (destino == null)
        {
            destino = new ZonaEnvio { CodigoDistrito = codigo };
            db.ZonasEnvio.Add(destino);
        }
        destino.Ciudad = zona.Ciudad.Trim();
        destino.Distrito = zona.Distrito.Trim();
        destino.Tarifa = zona.Tarifa;
        destino.Contraentrega = zona.Contraentrega;
        destino.Activa = zona.Activa;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { message = "Vuelve a cargar la zona y reintenta." }); }
        return Ok(destino);
    }

    [HttpPost("api/checkout/quote")]
    [EnableRateLimiting("catalog")]
    public async Task<IActionResult> Cotizar(DatosCotizacion dto, CancellationToken ct)
    {
        var zona = await db.ZonasEnvio.AsNoTracking().SingleOrDefaultAsync(z => z.Id == dto.ZonaId && z.Activa, ct);
        if (zona == null) return BadRequest(new { message = "La zona no está disponible." });

        var ids = dto.Items.Select(i => i.ProductoId).Distinct().ToList();
        var productos = await db.Productos.AsNoTracking().Include(p => p.Variantes.Where(v => v.Activo))
            .Where(p => p.Activo && ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        decimal subtotal = 0;
        var items = new List<object>();
        foreach (var lineas in dto.Items.GroupBy(i => (i.ProductoId, i.VarianteId)))
        {
            if (!productos.TryGetValue(lineas.Key.ProductoId, out var producto))
                return Conflict(new { message = "Un producto ya no está disponible." });
            var variante = producto.Variantes.SingleOrDefault(v => v.Id == lineas.Key.VarianteId);
            var stock = lineas.Key.VarianteId.HasValue ? variante?.Stock ?? 0
                : producto.Variantes.Count == 0 ? producto.Stock : 0;
            var cantidad = lineas.Sum(x => x.Cantidad);
            if (cantidad > stock) return Conflict(new { message = "El stock disponible cambió." });
            var precioUnitario = producto.PrecioOferta > 0 ? producto.PrecioOferta : producto.Precio;
            subtotal += precioUnitario * cantidad;
            items.Add(new { productoId = producto.Id, varianteId = variante?.Id, cantidad, precioUnitario,
                subtotal = precioUnitario * cantidad });
        }
        var total = subtotal + zona.Tarifa;
        var (cotizacionId, venceUtc) = cotizaciones.Crear(zona.Id, dto.Items, total);
        Response.Headers.CacheControl = "no-store";
        return Ok(new { zonaId = zona.Id, subtotal, costoEnvio = zona.Tarifa, total, zona.Contraentrega, cotizacionId, venceUtc, items });
    }

    public sealed record DatosZonaEnvio(
        [Required, MaxLength(80)] string Ciudad,
        [Required, MaxLength(80)] string Distrito,
        [Range(typeof(decimal), "0", "9999999")] decimal Tarifa,
        bool Contraentrega, bool Activa);

    public sealed record DatosCotizacion(
        [Range(1, int.MaxValue)] int ZonaId,
        [Required, MinLength(1), MaxLength(100)] List<ItemPedidoDto> Items);
}
