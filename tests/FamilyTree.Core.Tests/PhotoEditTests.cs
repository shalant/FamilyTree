using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.DTOs.Medium;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace FamilyTree.Core.Tests;

public class PhotoEditTests
{
    private static readonly Rgba32 Red = new(255, 0, 0), Blue = new(0, 0, 255);

    // 40 wide, 20 high: red on the left, blue on the right. PNG, so colours come back exactly.
    private static byte[] TwoColours()
    {
        using var image = new Image<Rgba32>(40, 20, Blue);
        for (var y = 0; y < 20; y++)
            for (var x = 0; x < 20; x++)
                image[x, y] = Red;
        using var ms = new MemoryStream();
        image.SaveAsPng(ms);
        return ms.ToArray();
    }

    private sealed record Sut(MediumService Service, FakeBlobStorageService Blob, TestDbContextFactory Db, Guid Id, string Url);

    private static async Task<Sut> UploadAsync()
    {
        var db = new TestDbContextFactory();
        var familyId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        await using (var ctx = db.CreateDbContext())
        {
            ctx.People.Add(new Person { Id = personId, FirstName = "Test", LastName = "Person", FamilyId = familyId });
            await ctx.SaveChangesAsync();
        }
        var blob = new FakeBlobStorageService();
        var service = new MediumService(db, blob, NullLogger<MediumService>.Instance, new FakeAuditLogService(),
            new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = familyId });
        using var stream = new MemoryStream(TwoColours());
        var made = await service.CreateAsync(
            new MediumUpsertDto { PersonId = personId, FileName = "a.png", MimeType = "image/png", Type = "photo" }, stream);
        Assert.True(made.Success, made.Message);
        await using var check = db.CreateDbContext();
        return new Sut(service, blob, db, made.Data!.Id, check.Media.Single().Url);
    }

    private static Image<Rgba32> Saved(Sut s) => Image.Load<Rgba32>(s.Blob.LastUploadedBytes);

    [Fact]
    public async Task TurningRight_PutsTheLeftSideOnTop()
    {
        var s = await UploadAsync();
        var result = await s.Service.EditAsync(s.Id, new PhotoEdit().TurnRight());

        Assert.True(result.Success, result.Message);
        using var image = Saved(s);
        Assert.Equal((20, 40), (image.Width, image.Height));
        Assert.Equal(Red, image[10, 2]);
        Assert.Equal(Blue, image[10, 37]);
    }

    [Fact]
    public async Task MirroredThenTurnedRight_IsWhatThePersonSaw()
    {
        var s = await UploadAsync();
        // Mirrored: blue on the left. Then turned right: blue on top.
        await s.Service.EditAsync(s.Id, new PhotoEdit().Mirror().TurnRight());

        using var image = Saved(s);
        Assert.Equal(Blue, image[10, 2]);
        Assert.Equal(Red, image[10, 37]);
    }

    [Fact]
    public async Task Cropping_KeepsThePartChosen()
    {
        var s = await UploadAsync();
        await s.Service.EditAsync(s.Id, new PhotoEdit { CropX = 0.5, CropWidth = 0.5 });

        using var image = Saved(s);
        Assert.Equal((20, 20), (image.Width, image.Height));
        Assert.Equal(Blue, image[0, 0]);
    }

    [Fact]
    public async Task TheUploadIsKept_ThroughSeveralEdits_AndComesBack()
    {
        var s = await UploadAsync();
        await s.Service.EditAsync(s.Id, new PhotoEdit().TurnRight());
        var second = await s.Service.EditAsync(s.Id, new PhotoEdit { BlackAndWhite = true });
        Assert.True(second.Data!.IsEdited);
        Assert.DoesNotContain(s.Url, s.Blob.Deleted);
        Assert.Single(s.Blob.Deleted, d => !d.StartsWith("thumb-"));   // the file from the first edit

        var back = await s.Service.RevertAsync(s.Id);

        Assert.True(back.Success, back.Message);
        Assert.False(back.Data!.IsEdited);
        await using var ctx = s.Db.CreateDbContext();
        Assert.Equal(s.Url, ctx.Media.Single().Url);
        Assert.Null(ctx.Media.Single().OriginalUrl);
        Assert.DoesNotContain(s.Url, s.Blob.Deleted);
    }

    [Fact]
    public async Task AProfilePhoto_FollowsTheEditAndTheRevert()
    {
        var s = await UploadAsync();
        await using (var ctx = s.Db.CreateDbContext())
        {
            ctx.People.Single().ProfilePhotoUrl = s.Url;
            await ctx.SaveChangesAsync();
        }

        await s.Service.EditAsync(s.Id, new PhotoEdit().TurnLeft());
        await using (var ctx = s.Db.CreateDbContext())
            Assert.Equal(ctx.Media.Single().Url, ctx.People.Single().ProfilePhotoUrl);

        await s.Service.RevertAsync(s.Id);
        await using (var ctx = s.Db.CreateDbContext())
            Assert.Equal(s.Url, ctx.People.Single().ProfilePhotoUrl);
    }

    [Fact]
    public async Task DeletingAnEditedPhoto_RemovesTheUploadToo()
    {
        var s = await UploadAsync();
        await s.Service.EditAsync(s.Id, new PhotoEdit().TurnRight());
        await s.Service.DeleteAsync(s.Id);

        Assert.Contains(s.Url, s.Blob.Deleted);
        Assert.Equal(2, s.Blob.Deleted.Count(d => !d.StartsWith("thumb-")));
    }

    [Fact]
    public async Task SomeoneElsesPhoto_CantBeEditedByAMember()
    {
        var s = await UploadAsync();
        await using var ctx = s.Db.CreateDbContext();
        var familyId = ctx.People.Single().FamilyId;
        var other = new MediumService(s.Db, s.Blob, NullLogger<MediumService>.Instance, new FakeAuditLogService(),
            new FakeCurrentUserService { UserId = Guid.NewGuid(), FamilyId = familyId });

        Assert.False((await other.EditAsync(s.Id, new PhotoEdit().TurnRight())).Success);
    }

    [Theory]
    [InlineData(0.6, 0.6, 1)]   // past the edge
    [InlineData(0, 1, 3)]       // brightness out of range
    public async Task ANonsenseEdit_IsRefused(double x, double width, double brightness)
    {
        var s = await UploadAsync();
        var result = await s.Service.EditAsync(s.Id, new PhotoEdit { CropX = x, CropWidth = width, Brightness = brightness });
        Assert.False(result.Success);
    }
}
