using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

public sealed class VerificacionCheckoutService(AppDbContext db, IDataProtectionProvider proteccion)
{
    public const string Cabecera = "X-NobleStep-Checkout-Proof";
    private readonly IDataProtector _protector = proteccion.CreateProtector("NobleStep.Checkout.CodigoInvitado.v1");
    private DbSet<VerificacionCheckout> Registros => db.Set<VerificacionCheckout>();

    public async Task<string?> EmitirAsync(string correo, CancellationToken ct)
    {
        var ahora = DateTime.UtcNow;
        var id = Hash(correo);
        var registro = await Registros.FindAsync([id], ct);
        var nuevo = registro == null;
        if (registro == null)
        {
            registro = new VerificacionCheckout { CorreoHash = id, VentanaUtc = ahora };
            Registros.Add(registro);
        }
        if (registro.ReenvioUtc > ahora) return null;
        if (registro.VentanaUtc.AddMinutes(10) <= ahora)
        {
            registro.VentanaUtc = ahora;
            registro.Intentos = 0;
            registro.Envios = 0;
        }
        if (registro.Envios >= 3 || registro.Intentos >= 5) return null;

        var codigo = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        registro.CodigoProtegido = _protector.Protect(codigo);
        registro.CodigoVenceUtc = ahora.AddMinutes(10);
        registro.ReenvioUtc = ahora.AddMinutes(1);
        registro.Envios++;
        registro.PruebaHash = null;
        registro.PruebaVenceUtc = ahora;
        try { return await GuardarAsync(registro, ct) ? codigo : null; }
        catch (DbUpdateException) when (nuevo)
        {
            db.Entry(registro).State = EntityState.Detached;
            if (await Registros.AnyAsync(r => r.CorreoHash == id, ct)) return null;
            throw;
        }
    }

    public async Task<string?> VerificarAsync(string correo, string codigo, CancellationToken ct)
    {
        var ahora = DateTime.UtcNow;
        var registro = await Registros.FindAsync([Hash(correo)], ct);
        if (registro?.CodigoProtegido == null || registro.CodigoVenceUtc <= ahora || registro.Intentos >= 5)
            return null;

        string esperado;
        try { esperado = _protector.Unprotect(registro.CodigoProtegido); }
        catch (CryptographicException) { return null; }
        registro.Intentos++;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(esperado), Encoding.ASCII.GetBytes(codigo)))
        {
            await GuardarAsync(registro, ct);
            return null;
        }

        var prueba = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        registro.CodigoProtegido = null;
        registro.PruebaHash = Hash(prueba);
        registro.PruebaVenceUtc = ahora.AddMinutes(10);
        return await GuardarAsync(registro, ct) ? prueba : null;
    }

    public async Task<bool> ConsumirAsync(string correo, string? prueba, CancellationToken ct)
    {
        if (prueba is not { Length: 64 } || !prueba.All(Uri.IsHexDigit)) return false;
        var id = Hash(correo);
        var hash = Hash(prueba);
        var ahora = DateTime.UtcNow;
        var version = Guid.NewGuid().ToString("N");
        return await Registros.Where(r => r.CorreoHash == id && r.PruebaHash == hash && r.PruebaVenceUtc > ahora)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.PruebaHash, (string?)null)
                .SetProperty(r => r.Version, version), ct) == 1;
    }

    private async Task<bool> GuardarAsync(VerificacionCheckout registro, CancellationToken ct)
    {
        registro.Version = Guid.NewGuid().ToString("N");
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    private static string Hash(string valor) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(valor)));
}
