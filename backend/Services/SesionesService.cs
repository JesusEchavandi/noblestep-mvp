using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

/// <summary>Persistent rotation: a used token is evidence of reuse and revokes its whole family.</summary>
public sealed class SesionesService(AppDbContext db, TimeProvider? clock = null)
{
    private DateTime Ahora => (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;
    public sealed record Emitida(string Token, SesionRefresco Sesion);
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static string Aleatorio() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    public async Task<Emitida> IniciarAsync(Usuario usuario, CancellationToken ct = default)
    {
        var result = Nueva(false, usuario.Id, usuario.VersionSesion, Ahora.AddHours(8));
        usuario.HashTokenRefresco = result.Sesion.Hash;
        usuario.ExpiracionTokenRefresco = result.Sesion.VenceUtc;
        db.SesionesRefresco.Add(result.Sesion);
        await db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<Emitida> IniciarAsync(ClienteEcommerce cliente, CancellationToken ct = default)
    {
        var result = Nueva(true, cliente.Id, cliente.VersionSesion, Ahora.AddDays(30));
        cliente.HashTokenRefresco = result.Sesion.Hash;
        cliente.ExpiracionTokenRefresco = result.Sesion.VenceUtc;
        db.SesionesRefresco.Add(result.Sesion);
        await db.SaveChangesAsync(ct);
        return result;
    }

    private Emitida Nueva(bool cliente, int id, int version, DateTime vence, string? familia = null)
    {
        var token = Aleatorio();
        return new(token, new SesionRefresco { FamiliaId = familia ?? Guid.NewGuid().ToString(),
            Hash = Hash(token), Cliente = cliente, TitularId = id, VersionSesion = version,
            CreadoUtc = Ahora, VenceUtc = vence });
    }

    public async Task<Emitida?> RenovarAsync(string token, bool cliente, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512) return null;
        var hash = Hash(token);
        // READ COMMITTED: after a losing compare-and-swap we must see the committed winner.
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct) : null;
        var actual = await db.SesionesRefresco.AsNoTracking().SingleOrDefaultAsync(x => x.Hash == hash && x.Cliente == cliente, ct);
        if (actual == null) return null;
        var now = Ahora;
        if (actual.RevocadoUtc != null || actual.VenceUtc <= now) return null;
        if (actual.ConsumidoUtc != null)
        {
            await RevocarFamiliaAsync(actual.FamiliaId, ct);
            if (tx != null) await tx.CommitAsync(ct);
            return null;
        }
        var cuentaValida = cliente
            ? await db.ClientesEcommerce.AnyAsync(x => x.Id == actual.TitularId && x.Activo && x.VersionSesion == actual.VersionSesion, ct)
            : await db.Usuarios.AnyAsync(x => x.Id == actual.TitularId && x.Activo && x.VersionSesion == actual.VersionSesion, ct);
        if (!cuentaValida) return null;

        if (db.Database.IsRelational())
        {
            var candidatas = db.SesionesRefresco.Where(x => x.Id == actual.Id && x.ConsumidoUtc == null &&
                x.RevocadoUtc == null && x.VenceUtc > now);
            candidatas = cliente
                ? candidatas.Where(s => db.ClientesEcommerce.Any(x => x.Id == s.TitularId && x.Activo && x.VersionSesion == s.VersionSesion))
                : candidatas.Where(s => db.Usuarios.Any(x => x.Id == s.TitularId && x.Activo && x.VersionSesion == s.VersionSesion));
            var changed = await candidatas.ExecuteUpdateAsync(set => set.SetProperty(x => x.ConsumidoUtc, now), ct);
            if (changed != 1)
            {
                await RevocarFamiliaAsync(actual.FamiliaId, ct);
                await tx!.CommitAsync(ct);
                return null;
            }
        }
        else
        {
            var tracked = await db.SesionesRefresco.FindAsync([actual.Id], ct);
            tracked!.ConsumidoUtc = now;
        }
        var result = Nueva(cliente, actual.TitularId, actual.VersionSesion, actual.VenceUtc, actual.FamiliaId);
        db.SesionesRefresco.Add(result.Sesion);
        // Legacy hash columns are compatibility metadata, not the authority for active families.
        if (cliente)
        {
            var owner = await db.ClientesEcommerce.FindAsync([actual.TitularId], ct);
            owner!.HashTokenRefresco = result.Sesion.Hash;
            owner.ExpiracionTokenRefresco = result.Sesion.VenceUtc;
        }
        else
        {
            var owner = await db.Usuarios.FindAsync([actual.TitularId], ct);
            owner!.HashTokenRefresco = result.Sesion.Hash;
            owner.ExpiracionTokenRefresco = result.Sesion.VenceUtc;
        }
        await db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);
        return result;
    }

    public async Task<bool> RevocarAsync(string token, bool cliente, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512) return false;
        var hash = Hash(token);
        var actual = await db.SesionesRefresco.AsNoTracking().SingleOrDefaultAsync(x => x.Hash == hash && x.Cliente == cliente, ct);
        if (actual == null) return false;
        await RevocarFamiliaAsync(actual.FamiliaId, ct);
        return true;
    }

    private async Task RevocarFamiliaAsync(string familia, CancellationToken ct)
    {
        var now = Ahora;
        if (db.Database.IsRelational())
            await db.SesionesRefresco.Where(x => x.FamiliaId == familia && x.RevocadoUtc == null)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.RevocadoUtc, now), ct);
        else
        {
            foreach (var row in await db.SesionesRefresco.Where(x => x.FamiliaId == familia).ToListAsync(ct)) row.RevocadoUtc = now;
            await db.SaveChangesAsync(ct);
        }
    }

    // Used on every JWT validation. Account version/active checks stay in the existing handler.
    public Task<bool> FamiliaActivaAsync(string familia, bool cliente, int titularId, int version, CancellationToken ct = default)
    {
        var now = Ahora;
        return db.SesionesRefresco.AnyAsync(x => x.FamiliaId == familia && x.Cliente == cliente &&
            x.TitularId == titularId && x.VersionSesion == version && x.RevocadoUtc == null && x.VenceUtc > now, ct);
    }
}
