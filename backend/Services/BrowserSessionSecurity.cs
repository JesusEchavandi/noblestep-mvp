using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NobleStep.Api.DTOs;

namespace NobleStep.Api.Services;

/// <summary>HTTP transport for browser renewal; business authentication remains in its services.</summary>
public sealed class BrowserSessionSecurity(IConfiguration configuration, IWebHostEnvironment environment, IAntiforgery antiforgery)
{
    public string CookieName(bool customer) => (environment.IsDevelopment() ? "ns-dev-" : "__Host-ns-") + (customer ? "customer" : "staff");

    public bool IsBrowser(HttpRequest request, bool customer) => request.Headers.ContainsKey("Origin") ||
        request.Headers.ContainsKey("X-NobleStep-Browser") || request.Cookies.ContainsKey(CookieName(customer));

    public bool IsAllowedOrigin(HttpRequest request)
    {
        var value = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(value) && HttpMethods.IsGet(request.Method) &&
            string.Equals(request.Headers["Sec-Fetch-Site"], "same-origin", StringComparison.OrdinalIgnoreCase) &&
            request.Host.HasValue)
        {
            value = $"{request.Scheme}://{request.Host.Value}";
        }
        if (!Uri.TryCreate(value, UriKind.Absolute, out var origin) || origin.GetLeftPart(UriPartial.Authority) != value)
            return false;
        if (environment.IsDevelopment())
            return origin.Scheme is "http" or "https" && origin.Host is "localhost" or "127.0.0.1";
        return origin.Scheme == "https" && (configuration["Cors:AllowedOrigins"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(value, StringComparer.Ordinal);
    }

    public async Task<bool> ValidateAsync(HttpContext context)
    {
        if (!IsAllowedOrigin(context.Request) || !context.Request.Headers.ContainsKey("X-NobleStep-Browser")) return false;
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    public void Write(HttpContext context, bool customer, string refresh, DateTime expires)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Cookies.Append(CookieName(customer), refresh, Options(context, expires));
    }

    public void Clear(HttpContext context, bool customer) => context.Response.Cookies.Delete(CookieName(customer), Options(context, null));

    private CookieOptions Options(HttpContext context, DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = !environment.IsDevelopment() || context.Request.IsHttps,
        SameSite = environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.None,
        Path = "/",
        // No Domain: host-only. __Host- prefix prevents overriding it from a sibling host.
        Expires = expires.HasValue ? new DateTimeOffset(DateTime.SpecifyKind(expires.Value, DateTimeKind.Utc)) : null,
        IsEssential = true
    };
}

public sealed class BrowserSessionFilter(BrowserSessionSecurity security) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var customer = http.Request.Path.StartsWithSegments("/api/ecommerce");
        var action = http.Request.Path.Value?.Split('/').Last() ?? "";
        if (action is not ("login" or "register" or "refresh" or "refresh-token" or "revoke" or "logout"))
        { await next(); return; }
        if (!security.IsBrowser(http.Request, customer))
        { await next(); return; } // Explicit bearer clients retain their existing API contract.
        if (!await security.ValidateAsync(http))
        {
            context.Result = new ObjectResult(new { code = "csrf_invalid", message = "No se pudo verificar el origen de la solicitud. Recarga la página." }) { StatusCode = 403 };
            return;
        }
        foreach (var argument in context.ActionArguments.Values)
        {
            var refresh = http.Request.Cookies[security.CookieName(customer)] ?? "";
            if (argument is TokenRefrescoDto staff) staff.TokenRefresco = refresh;
            if (argument is TokenRefrescoEcommerceDto shopper) shopper.TokenRefresco = refresh;
        }
        var result = await next();
        http.Response.Headers.CacheControl = "no-store";
        if (result.Result is OkObjectResult ok)
        {
            if (ok.Value is RespuestaInicioSesionConRefrescoDto staff)
            { security.Write(http, false, staff.TokenRefresco, staff.ExpiracionTokenRefresco); staff.TokenRefresco = ""; }
            if (ok.Value is RespuestaAutenticacionEcommerceDto shopper)
            { security.Write(http, true, shopper.TokenRefresco, shopper.ExpiracionTokenRefresco); shopper.TokenRefresco = ""; }
        }
        if (action is "revoke" or "logout" || result.Result is UnauthorizedObjectResult)
            security.Clear(http, customer);
    }
}
