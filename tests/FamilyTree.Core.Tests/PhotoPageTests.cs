using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.DTOs.Medium;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace FamilyTree.Core.Tests;

public class PhotoPageTests
{
    private static readonly Guid Family = Guid.NewGuid(), Other = Guid.NewGuid();

    // Rose is in photos 0, 1 and 2, Sam in photo 2; photo 0 has no caption. Higher numbers are newer.
    private static async Task<(TestDbContextFactory Db, Guid Rose, Guid Sam)> SeedAsync()
    {
        var db = new TestDbContextFactory();
        var rose = new Person { Id = Guid.NewGuid(), FirstName = "Rose", LastName = "Garden", FamilyId = Family };
        var sam = new Person { Id = Guid.NewGuid(), FirstName = "Sam", LastName = "Stone", FamilyId = Family };
        await using var ctx = db.CreateDbContext();
        ctx.People.AddRange(rose, sam);
        string?[] captions = [null, "Summer porch", "Wedding day"];
        for (var i = 0; i < 3; i++)
        {
            var id = Guid.NewGuid();
            ctx.Media.Add(new Medium
            {
                Id = id, PersonId = rose.Id, Caption = captions[i], Type = "photo", FileName = $"{i}.png", MimeType = "image/png",
                Url = $"https://acct.blob.core.windows.net/media/photo-{i}.png", CreatedAt = new DateTime(2020, 1, 1 + i),
                People = { new MediumPerson { PersonId = rose.Id } }
            });
            if (i == 2) ctx.MediaPeople.Add(new MediumPerson { MediumId = id, PersonId = sam.Id });
        }
        ctx.Media.Add(new Medium
        {
            Id = Guid.NewGuid(), PersonId = rose.Id, Type = "record", FileName = "r.png", Url = "https://fake-blob/r.png",
            People = { new MediumPerson { PersonId = rose.Id } }
        });
        await ctx.SaveChangesAsync();
        return (db, rose.Id, sam.Id);
    }

    private static MediumService Service(TestDbContextFactory db, Guid? family) =>
        new(db, new FakeBlobStorageService(), NullLogger<MediumService>.Instance, new FakeAuditLogService(),
            new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = family });

    private static async Task<(string Files, int Total)> FilesAsync(TestDbContextFactory db, PhotoQuery query, Guid? family = null)
    {
        var page = (await Service(db, family ?? Family).GetPhotosAsync(query)).Data!;
        return (string.Join(",", page.Items.Select(i => i.FileName)), page.Total);
    }

    [Fact]
    public async Task PagesNewestFirst_AndCountsEveryPhoto()
    {
        var (db, _, _) = await SeedAsync();
        Assert.Equal(("2.png,1.png", 3), await FilesAsync(db, new() { Take = 2 }));
        Assert.Equal(("0.png", 3), await FilesAsync(db, new() { Take = 2, Skip = 2 }));
        Assert.Equal(("0.png,1.png,2.png", 3), await FilesAsync(db, new() { OldestFirst = true }));
    }

    [Theory]
    [InlineData("porch", "1.png")]
    [InlineData("STONE", "2.png")]
    [InlineData("sam wedding", "2.png")]
    [InlineData("sam porch", "")]
    public async Task SearchesCaptionsAndNames_EveryWordMustMatch(string words, string expected)
    {
        var (db, _, _) = await SeedAsync();
        Assert.Equal(expected, (await FilesAsync(db, new() { Search = words })).Files);
    }

    [Fact]
    public async Task FiltersByPersonAndMissingCaption()
    {
        var (db, _, sam) = await SeedAsync();
        Assert.Equal("2.png", (await FilesAsync(db, new() { PersonId = sam })).Files);
        Assert.Equal("0.png", (await FilesAsync(db, new() { WithoutCaption = true })).Files);
    }

    [Fact]
    public async Task AnotherFamily_SeesNothing()
    {
        var (db, rose, _) = await SeedAsync();
        Assert.Equal(("", 0), await FilesAsync(db, new() { PersonId = rose }, Other));
    }

    [Fact]
    public async Task MissingSmallCopies_AreMadeAheadOfTime_OnlyOnce_AndStaySmall()
    {
        var (db, _, _) = await SeedAsync();
        var blobs = new NamedBlobs();
        // Random noise is the worst case for JPEG.
        using (var image = new Image<Rgba32>(1600, 1600))
        using (var ms = new MemoryStream())
        {
            var random = new Random(1);
            image.ProcessPixelRows(rows =>
            {
                for (var y = 0; y < rows.Height; y++)
                    foreach (ref var pixel in rows.GetRowSpan(y))
                        pixel = new Rgba32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
            });
            image.SaveAsPng(ms);
            blobs.Files["photo-1.png"] = ms.ToArray();   // photo-0 and photo-2 are missing from storage
        }
        var done = new HashSet<string>();

        Assert.Equal(1, await ThumbnailBackfill.RunAsync(db, blobs, done, NullLogger.Instance, default));
        Assert.True(blobs.Files["thumb-photo-1.jpg"].Length <= Thumbnails.MaxBytes);
        Assert.Equal(0, await ThumbnailBackfill.RunAsync(db, blobs, done, NullLogger.Instance, default));
    }

    private sealed class NamedBlobs : IBlobStorageService
    {
        public Dictionary<string, byte[]> Files { get; } = [];
        private static string Name(string id) => id.Split('/').Last();

        public async Task<string> UploadAsync(Stream fileStream, string fileName, string? mimeType = null, CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            await fileStream.CopyToAsync(ms, ct);
            Files[fileName] = ms.ToArray();
            return fileName;
        }

        public Task<Stream> DownloadAsync(string fileIdentifier, CancellationToken ct = default) =>
            Files.TryGetValue(Name(fileIdentifier), out var bytes)
                ? Task.FromResult<Stream>(new MemoryStream(bytes))
                : Task.FromException<Stream>(new Azure.RequestFailedException(404, "gone"));

        public Task<bool> DeleteAsync(string fileIdentifier, CancellationToken ct = default) =>
            Task.FromResult(Files.Remove(Name(fileIdentifier)));
        public Task<bool> ExistsAsync(string fileIdentifier, CancellationToken ct = default) =>
            Task.FromResult(Files.ContainsKey(Name(fileIdentifier)));
    }

    [Fact]
    public async Task ASmallCopy_IsMadeOnce_OnlyForTheFamily_AndGoesWithItsPhoto()
    {
        var (db, _, _) = await SeedAsync();
        var blobs = new NamedBlobs();
        using (var image = new Image<Rgba32>(1600, 800))
        using (var ms = new MemoryStream())
        {
            image.SaveAsPng(ms);
            blobs.Files["photo-1.png"] = ms.ToArray();
        }
        MediaAccessService Access(Guid family) => new(db, blobs, NullLogger<MediaAccessService>.Instance,
            new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = family });

        Assert.False((await Access(Other).OpenSmallAsync("photo-1.png")).Success);
        Assert.Single(blobs.Files);

        var small = await Access(Family).OpenSmallAsync("photo-1.png");

        Assert.Equal("image/jpeg", small.Data!.ContentType);
        using (var copy = Image.Load(small.Data.Content))
            Assert.Equal((480, 240), (copy.Width, copy.Height));
        Assert.Contains("thumb-photo-1.jpg", blobs.Files.Keys);

        var admin = new MediumService(db, blobs, NullLogger<MediumService>.Instance, new FakeAuditLogService(),
            new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = Family, IsAdmin = true });
        await using var ctx = db.CreateDbContext();
        await admin.DeleteAsync(ctx.Media.Single(m => m.FileName == "1.png").Id);
        Assert.Empty(blobs.Files);
    }
}
