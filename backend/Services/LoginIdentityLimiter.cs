using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using NobleStep.Api.DTOs;

namespace NobleStep.Api.Services;

public sealed class LoginIdentityLimitOptions
{
    public const string Section = "Security:LoginIdentity";
    public int Attempts { get; set; } = 5;
    public int WindowMinutes { get; set; } = 1;
    public int MaxIdentities { get; set; } = 10_000;
}

/// <summary>Bounded, process-local identity budget in addition to the existing IP limiter.</summary>
public sealed class LoginIdentityLimiter(IOptions<LoginIdentityLimitOptions> options, TimeProvider? clock = null)
{
    private sealed record Window(int Count, DateTimeOffset Until);
    private readonly object gate = new();
    private readonly Dictionary<string, Window> windows = new(StringComparer.Ordinal);
    private readonly int attempts = Math.Clamp(options.Value.Attempts, 1, 20);
    private readonly int minutes = Math.Clamp(options.Value.WindowMinutes, 1, 15);
    private readonly int capacity = Math.Clamp(options.Value.MaxIdentities, 1, 100_000);
    private DateTimeOffset nextSweep;
    public int PartitionCount { get { lock (gate) return windows.Count; } }

    public bool TryAcquire(bool customer, string identity, out TimeSpan retryAfter)
    {
        if (identity.Length > 320) { retryAfter = TimeSpan.FromSeconds(1); return false; }
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        var key = Key(customer, identity);
        lock (gate)
        {
            if (nextSweep <= now || windows.Count >= capacity)
            {
                foreach (var expired in windows.Where(x => x.Value.Until <= now).Select(x => x.Key).ToArray()) windows.Remove(expired);
                nextSweep = now.AddMinutes(1);
            }
            if (windows.TryGetValue(key, out var expiredCurrent) && expiredCurrent.Until <= now) windows.Remove(key);
            if (windows.TryGetValue(key, out var current))
            {
                retryAfter = current.Until - now;
                if (current.Count >= attempts) return false;
                windows[key] = current with { Count = current.Count + 1 };
                return true;
            }
            if (windows.Count >= capacity)
            {
                // Fail closed: do not discard active budgets to make room for an attacker.
                retryAfter = TimeSpan.FromSeconds(Math.Max(1, windows.Values.Min(x => (x.Until - now).TotalSeconds)));
                return false;
            }
            windows.Add(key, new Window(1, now.AddMinutes(minutes)));
            retryAfter = TimeSpan.Zero;
            return true;
        }
    }

    private static string Key(bool customer, string identity)
    {
        var normalized = new string(identity.Trim().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToUpperInvariant();
        // Never retain the submitted username, email, password or IP in the budget.
        return (customer ? "customer:" : "staff:") + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}

public sealed class LoginIdentityFilter(LoginIdentityLimiter limiter) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        string? identity = null;
        var customer = false;
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is InicioSesionDto staff) identity = staff.NombreUsuario;
            if (argument is InicioSesionEcommerceDto shopper) { identity = shopper.Correo; customer = true; }
        }
        // ApiController model validation normally rejects absent/invalid identity before this filter.
        if (string.IsNullOrWhiteSpace(identity)) { await next(); return; }
        if (identity.Length > 320)
        {
            context.Result = new BadRequestObjectResult(new { code = "invalid_identity", message = "La identidad de acceso supera el tamaño permitido." });
            return;
        }
        if (!limiter.TryAcquire(customer, identity, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = Math.Max(1, Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.Result = new ObjectResult(new { code = "login_identity_limited", message = "Demasiados intentos. Espera unos minutos antes de volver a intentarlo." }) { StatusCode = 429 };
            return;
        }
        await next();
    }
}
