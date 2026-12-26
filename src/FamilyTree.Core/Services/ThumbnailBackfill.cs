using Azure;
using FamilyTree.Core.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

/// <summary>
/// Makes every small copy that is missing, so no visitor waits while one is made. Serves nothing to
/// anyone, so it is not scoped to a family; <see cref="MediaAccessService"/> still decides who sees what.
/// </summary>
public static class ThumbnailBackfill
{
    /// <param name="done">Names already dealt with, kept by the caller so they aren't asked about again.</param>
    /// <returns>How many small copies were made.</returns>
    public static async Task<int> RunAsync(IDbContextFactory<AppDbContext> dbFactory, IBlobStorageService blobStorage,
        ISet<string> done, ILogger logger, CancellationToken ct)
    {
        List<string> urls;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            urls = await db.Media.Where(m => m.Type == "photo").Select(m => m.Url).ToListAsync(ct);
            urls.AddRange(await db.People.Where(p => p.ProfilePhotoUrl != null).Select(p => p.ProfilePhotoUrl!).ToListAsync(ct));
        }

        var made = 0;
        foreach (var url in urls)
        {
            if (MediaPaths.BlobName(url) is not { } name || done.Contains(name)) continue;
            var thumb = Thumbnails.NameFor(name);
            try
            {
                if (!await blobStorage.ExistsAsync(thumb, ct))
                {
                    using var photo = new MemoryStream();
                    await using (var stored = await blobStorage.DownloadAsync(name, ct))
                        await stored.CopyToAsync(photo, ct);
                    photo.Position = 0;
                    if (await Thumbnails.MakeAsync(photo, ct) is { } bytes)
                    {
                        using var copy = new MemoryStream(bytes);
                        await blobStorage.UploadAsync(copy, thumb, "image/jpeg", ct);
                        made++;
                    }
                }
                done.Add(name);
            }
            // A missing file is reported when someone opens it, with whose it is.
            catch (RequestFailedException ex) when (ex.Status == 404) { done.Add(name); }
            catch (SixLabors.ImageSharp.ImageFormatException ex)
            {
                logger.LogWarning(ex, "Couldn't make a small copy of {Blob}", name);
                done.Add(name);
            }
        }
        return made;
    }
}
