using NobleStep.Api.Helpers;
using Xunit;

namespace NobleStep.Api.Tests;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("admin123", false)]
    [InlineData("            ", false)]
    [InlineData("  FraseSegura2026  ", true)]
    [InlineData("ClaveSegura2026", true)]
    public void NuevasContrasenas_ValidanLongitudSinEliminarEspacios(string value, bool expected)
        => Assert.Equal(expected, ContrasenaSeguraAttribute.EsValida(value));

    [Fact]
    public void LimiteBcrypt_SeAplicaABytesUtf8()
    {
        Assert.True(ContrasenaSeguraAttribute.EsValida(new string('á', 36)));
        Assert.False(ContrasenaSeguraAttribute.EsValida(new string('á', 37)));
        Assert.True(ContrasenaSeguraAttribute.EsValida(new string('a', 72)));
        Assert.False(ContrasenaSeguraAttribute.EsValida(new string('a', 73)));
    }

    [Fact]
    public void EdicionOpcional_NoObligaACambiarLaContrasena()
    {
        var validation = new ContrasenaSeguraAttribute { Opcional = true };
        Assert.True(validation.IsValid(null));
        Assert.True(validation.IsValid(""));
        Assert.False(validation.IsValid("weak"));
    }
}
