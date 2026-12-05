using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace FamilyTree.Core.Tests;

// 2026-12-04: multi-megabyte photos were downloaded to be drawn in 68px circles.
public class PhotoThumbnailTests
{
    private const string Blob = "https://arborkin.blob.core.windows.net/media/";

    private static byte[] Jpeg(int width, int height)
    {
        using var image = new Image<Rgb24>(width, height);
        image.Metadata.ExifProfile = new ExifProfile();
        image.Metadata.ExifProfile.SetValue(ExifTag.Make, "Camera");
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    [Theory]
    [InlineData(1200, 800, 480, 320)]
    [InlineData(800, 1200, 320, 480)]
    [InlineData(100, 50, 100, 50)]
    public async Task Thumbnail_ShrinksTheShortSide_AndDropsCameraDetails(int w, int h, int outW, int outH)
    {
        using var small = await PhotoThumbnail.CreateAsync(new MemoryStream(Jpeg(w, h)));

        using var image = await Image.LoadAsync(small!);
        (image.Width, image.Height).Should().Be((outW, outH));
        image.Metadata.ExifProfile.Should().BeNull();
    }

    [Fact]
    public async Task SomethingThatIsNotAPhoto_HasNoThumbnail() =>
        (await PhotoThumbnail.CreateAsync(new MemoryStream([1, 2, 3]))).Should().BeNull();

    [Fact]
    public async Task FirstRequest_MakesAndStoresTheThumbnail_ForTheFamilyOnly()
    {
        var db = new TestDbContextFactory();
        var family = Guid.NewGuid();
        await using (var ctx = db.CreateDbContext())
        {
            ctx.People.Add(new Person
            {
                Id = Guid.NewGuid(), FirstName = "Ada", LastName = "Lane", FamilyId = family,
                ProfilePhotoUrl = Blob + "photo-1.jpg", CreatedAt = DateTime.UtcNow,
            });
            await ctx.SaveChangesAsync();
        }
        var blobs = new Blobs { Files = { ["photo-1.jpg"] = Jpeg(1200, 800) } };
        MediaAccessService Service(Guid familyId) => new(
            db, blobs, NullLogger<MediaAccessService>.Instance,
            new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = familyId });

        var stranger = await Service(Guid.NewGuid()).OpenAsync("photo-1.jpg", thumbnail: true);
        stranger.Success.Should().BeFalse();
        blobs.Files.Should().HaveCount(1);

        var own = await Service(family).OpenAsync("photo-1.jpg", thumbnail: true);
        own.Data!.ContentType.Should().Be("image/webp");
        blobs.Files.Should().ContainKey("photo-1-thumbnail.webp");

        var full = await Service(family).OpenAsync("photo-1.jpg");
        full.Data!.Content.Length.Should().Be(blobs.Files["photo-1.jpg"].Length);
    }

    private sealed class Blobs : IBlobStorageService
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public async Task<string> UploadAsync(Stream fileStream, string fileName, string? mimeType = null, CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            await fileStream.CopyToAsync(ms, ct);
            Files[fileName] = ms.ToArray();
            return Blob + fileName;
        }

        public Task<Stream> DownloadAsync(string id, CancellationToken ct = default) =>
            Task.FromResult<Stream>(new MemoryStream(Files[id]));

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => Task.FromResult(Files.Remove(id));

        public Task<bool> ExistsAsync(string id, CancellationToken ct = default) => Task.FromResult(Files.ContainsKey(id));
    }
}
