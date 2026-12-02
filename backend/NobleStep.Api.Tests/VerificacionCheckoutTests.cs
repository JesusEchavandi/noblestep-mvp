using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Services;
using NobleStep.Api.Tests.Helpers;

namespace NobleStep.Api.Tests;

public sealed class VerificacionCheckoutTests
{
    [Fact]
    public async Task Verificar_RechazaUnCodigoVencido()
    {
        await using var db = TestDbContextFactory.Create();
        var servicio = new VerificacionCheckoutService(db, new EphemeralDataProtectionProvider());
        const string correo = "invitado@example.invalid";
        var codigo = await servicio.EmitirAsync(correo, CancellationToken.None);
        Assert.NotNull(codigo);

        var registro = await db.VerificacionesCheckout.SingleAsync();
        registro.CodigoVenceUtc = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        Assert.Null(await servicio.VerificarAsync(correo, codigo, CancellationToken.None));
    }
}
