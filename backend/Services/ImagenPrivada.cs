using SkiaSharp;

namespace NobleStep.Api.Services;

public sealed record ImagenRecodificada(byte[] Contenido, string TipoContenido);

/// <summary>Decode before accepting. Fresh pixel encoding strips metadata and appended payloads.</summary>
public static class ImagenPrivada
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public static ImagenRecodificada? Recodificar(byte[]? contenido)
    {
        if (contenido is not { Length: > 0 and <= MaxBytes }) return null;
        using var stream = new SKMemoryStream(contenido);
        using var codec = SKCodec.Create(stream);
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg)) return null;
        var dimensions = codec.Info;
        if (dimensions.Width is <= 0 or > 4096 || dimensions.Height is <= 0 or > 4096 ||
            (long)dimensions.Width * dimensions.Height > 12_000_000 || codec.FrameCount > 1) return null;
        var info = new SKImageInfo(dimensions.Width, dimensions.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success) return null;
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(codec.EncodedFormat, 92);
        if (encoded == null || encoded.Size is <= 0 or > MaxBytes) return null;
        return new(encoded.ToArray(), codec.EncodedFormat == SKEncodedImageFormat.Png ? "image/png" : "image/jpeg");
    }
}
