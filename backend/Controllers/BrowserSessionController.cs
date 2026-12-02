using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NobleStep.Api.Data;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth/session")]
[Route("api/ecommerce/auth/session")]
public sealed class BrowserSessionController(BrowserSessionSecurity security, IAntiforgery antiforgery, AppDbContext db) : ControllerBase
{
    [HttpGet("csrf")]
    public IActionResult Csrf()
    {
        if (!security.IsAllowedOrigin(Request)) return StatusCode(403);
        Response.Headers.CacheControl = "no-store";
        return Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
    }

    // Cookie + CSRF suffice; logout also works after the access JWT has expired.
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (!await security.ValidateAsync(HttpContext)) return StatusCode(403, new { code = "csrf_invalid" });
        var customer = Request.Path.StartsWithSegments("/api/ecommerce");
        var refresh = Request.Cookies[security.CookieName(customer)];
        if (!string.IsNullOrEmpty(refresh))
        {
            await new SesionesService(db).RevocarAsync(refresh, customer, HttpContext.RequestAborted);
        }
        security.Clear(HttpContext, customer);
        Response.Headers.CacheControl = "no-store";
        return Ok(new { message = "Sesión cerrada." });
    }
}
