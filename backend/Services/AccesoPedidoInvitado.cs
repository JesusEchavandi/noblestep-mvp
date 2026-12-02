using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace NobleStep.Api.Services;

public sealed class AccesoPedidoInvitado(IDataProtectionProvider dataProtection)
{
    public const string Esquema = "InvitadoPedido";
    public const string Cabecera = "X-NobleStep-Guest-Order";
    public const string ClaimPedido = "guestOrderId";
    private readonly ITimeLimitedDataProtector _protector = dataProtection
        .CreateProtector("NobleStep.PedidoInvitado.Comprobantes.v1").ToTimeLimitedDataProtector();

    public string Crear(int pedidoId) =>
        _protector.Protect(pedidoId.ToString(CultureInfo.InvariantCulture), TimeSpan.FromMinutes(15));

    public bool Validar(string token, out int pedidoId)
    {
        pedidoId = 0;
        if (token.Length is 0 or > 1024) return false;
        try
        {
            return int.TryParse(_protector.Unprotect(token), NumberStyles.None, CultureInfo.InvariantCulture, out pedidoId)
                && pedidoId > 0;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException) { return false; }
    }
}

public sealed class AutenticacionPedidoInvitado(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, AccesoPedidoInvitado acceso) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(AccesoPedidoInvitado.Cabecera, out var valores))
            return Task.FromResult(AuthenticateResult.NoResult());
        if (valores.Count != 1 || !acceso.Validar(valores.ToString(), out var pedidoId))
            return Task.FromResult(AuthenticateResult.Fail("La sesión de invitado ya no está disponible."));

        var identidad = new ClaimsIdentity(
            [new Claim(AccesoPedidoInvitado.ClaimPedido, pedidoId.ToString(CultureInfo.InvariantCulture))], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidad), Scheme.Name)));
    }
}
