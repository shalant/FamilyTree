using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace FamilyTree.Core.Services;

/// <summary>
/// Small copies of photos, so a page of them doesn't download every full picture. Each is made the
/// first time it is asked for and kept in storage beside its photo.
/// </summary>
public static class Thumbnails
{
    private const int Edge = 480;
    public const int MaxBytes = 100_000;

    // Decoding a large photo takes memory; a page asks for dozens at once.
    private static readonly SemaphoreSlim Making = new(2);

    public static string NameFor(string blobName) => $"thumb-{Path.GetFileNameWithoutExtension(blobName)}.jpg";

    /// <summary>The name of the small copy of a stored photo URL, or null if it can't have one.</summary>
    public static string? NameForUrl(string url) => MediaPaths.BlobName(url) is { } name ? NameFor(name) : null;

    /// <summary>A small JPEG, or null if these bytes aren't a format the app decodes.</summary>
    public static async Task<byte[]?> MakeAsync(Stream photo, CancellationToken ct)
    {
        IImageFormat? format = null;
        try { format = await Image.DetectFormatAsync(photo, ct); }
        catch (UnknownImageFormatException) { }
        if (format != JpegFormat.Instance && format != PngFormat.Instance
            && format != WebpFormat.Instance && format != GifFormat.Instance)
            return null;

        photo.Position = 0;
        await Making.WaitAsync(ct);
        try
        {
            using var image = await Image.LoadAsync(photo, ct);
            image.Mutate(x => x.AutoOrient().BackgroundColor(Color.White));
            if (image.Width > Edge || image.Height > Edge)
                image.Mutate(x => x.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(Edge, Edge) }));
            // A very busy picture can be large at 480px, so give up quality until it is small.
            using var output = new MemoryStream();
            for (var quality = 80; ; quality -= 15)
            {
                output.SetLength(0);
                await image.SaveAsync(output, new JpegEncoder { Quality = quality }, ct);
                if (output.Length <= MaxBytes || quality <= 20) return output.ToArray();
            }
        }
        finally
        {
            Making.Release();
        }
    }
}
