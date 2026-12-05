using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace FamilyTree.Core.Services;

/// <summary>
/// The small copy of a photo that tree circles and grids show, stored beside it as
/// "{name}-thumbnail.webp" (2026-12-04: multi-megabyte photos were drawn in 68px circles).
/// </summary>
public static class PhotoThumbnail
{
    /// <summary>Short side in pixels: an 80px circle on a 3x screen, with room to zoom.</summary>
    public const int ShortSide = 320;

    public const string ContentType = "image/webp";

    // Decoding a phone photo takes tens of megabytes, and a first tree view asks for many at once.
    private static readonly SemaphoreSlim Decoding = new(2);

    public static string NameFor(string blobName) =>
        Path.GetFileNameWithoutExtension(blobName) + "-thumbnail.webp";

    /// <summary>The thumbnail, or null if the file isn't a photo that can be decoded.</summary>
    public static async Task<MemoryStream?> CreateAsync(Stream source, CancellationToken ct = default)
    {
        await Decoding.WaitAsync(ct);
        try
        {
            using var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, ct);
            buffer.Position = 0;

            // Same limit as MediumService: only these decoders ever see a user's bytes.
            var format = await Image.DetectFormatAsync(buffer, ct);
            if (format != JpegFormat.Instance && format != PngFormat.Instance
                && format != WebpFormat.Instance && format != GifFormat.Instance)
                return null;

            buffer.Position = 0;
            using var image = await Image.LoadAsync(buffer, ct);
            image.Mutate(x => x.AutoOrient());
            if (Math.Min(image.Width, image.Height) > ShortSide)
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Mode = ResizeMode.Min,
                    Size = new Size(ShortSide, ShortSide),
                }));

            // A thumbnail needs no camera details or GPS position.
            image.Metadata.ExifProfile = null;
            image.Metadata.XmpProfile = null;

            var output = new MemoryStream();
            await image.SaveAsWebpAsync(output, ct);
            output.Position = 0;
            return output;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
        finally
        {
            Decoding.Release();
        }
    }
}
