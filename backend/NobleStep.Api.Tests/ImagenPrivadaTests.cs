using NobleStep.Api.Services;
using SkiaSharp;
namespace NobleStep.Api.Tests;
public class ImagenPrivadaTests
{
    [Fact]
    public void RechazaArchivoConFirmaSinPixelesValidos()
    {
        Assert.Null(ImagenPrivada.Recodificar(new byte[] {137,80,78,71,13,10,26,10}));
        Assert.Null(ImagenPrivada.Recodificar("<svg/>"u8.ToArray()));
    }
    [Fact]
    public void RecodificaPixelesYRetiraContenidoAgregado()
    {
        using var bitmap = new SKBitmap(2, 2);
        bitmap.Erase(SKColors.Red);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var original = data.ToArray().Concat("PRIVATE-APPENDED-PAYLOAD"u8.ToArray()).ToArray();
        var result = ImagenPrivada.Recodificar(original);
        Assert.NotNull(result);
        Assert.Equal("image/png", result.TipoContenido);
        Assert.DoesNotContain("PRIVATE-APPENDED-PAYLOAD", System.Text.Encoding.UTF8.GetString(result.Contenido));
        using var decoded = SKBitmap.Decode(result.Contenido);
        Assert.Equal(2, decoded.Width);
        Assert.Equal(2, decoded.Height);
    }
    [Fact]
    public void RechazaDimensionQueExcedeLimite()
    {
        using var bitmap = new SKBitmap(4097, 1);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        Assert.Null(ImagenPrivada.Recodificar(data.ToArray()));
    }
}
