using FamilyTree.Core.Services;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

/// <summary>Photos shown small load the small copy: full pictures made the tree slow (2026-12-25).</summary>
public class SmallPhotoPathTests
{
    [Theory]
    [InlineData("/media/photo-1.jpg", "/media/photo-1.jpg?size=small")]
    [InlineData("https://example.com/me.jpg", "https://example.com/me.jpg")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void Small_AsksForTheSmallCopyOnlyOfTheAppsOwnPhotos(string? url, string? expected) =>
        MediaPaths.Small(url).Should().Be(expected);
}
