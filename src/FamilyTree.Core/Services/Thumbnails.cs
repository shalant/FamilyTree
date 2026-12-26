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
            using var output = new MemoryStream();
            await image.SaveAsync(output, new JpegEncoder { Quality = 80 }, ct);
            return output.ToArray();
        }
        finally
        {
            Making.Release();
        }
    }
}
