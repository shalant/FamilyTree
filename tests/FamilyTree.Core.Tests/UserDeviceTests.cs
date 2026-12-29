using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

public class UserDeviceTests
{
    private const string IPhone = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1";
    private const string WindowsEdge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0";
    private readonly TestDbContextFactory _db = new();

    private readonly FakeLocator _locator = new();

    private sealed class FakeLocator : IIpLocator
    {
        public List<string> Asked { get; } = [];
        public Task<string?> LocateAsync(string ipAddress, CancellationToken ct = default)
        {
            Asked.Add(ipAddress);
            return Task.FromResult<string?>("Springfield, Illinois, United States");
        }
    }

    private UserDeviceService Service() => new(_db, _locator, NullLogger<UserDeviceService>.Instance);

    [Fact]
    public async Task RecordAsync_AsksForATownOnlyWhenTheAddressIsNew()
    {
        var user = await AddUserAsync();

        var first = await Service().RecordAsync(user, IPhone, "203.0.113.7");
        first.Should().NotBeNull();
        await Service().LocateAsync(first!.Value);
        (await Service().RecordAsync(user, IPhone, "203.0.113.7")).Should().BeNull();

        await using (var ctx = _db.CreateDbContext())
            (await ctx.UserDevices.SingleAsync()).Location.Should().Be("Springfield, Illinois, United States");

        (await Service().RecordAsync(user, IPhone, "198.51.100.2")).Should().Be(first);
        await using var after = _db.CreateDbContext();
        var row = await after.UserDevices.SingleAsync();
        row.IpAddress.Should().Be("198.51.100.2");
        row.Location.Should().BeNull("the old town belonged to the old address");
        _locator.Asked.Should().Equal("203.0.113.7");
    }

    [Fact]
    public async Task RecordAsync_ForgetsAddressesOlderThan90Days()
    {
        var user = await AddUserAsync();
        await Service().RecordAsync(user, IPhone, "203.0.113.7");
        await using (var ctx = _db.CreateDbContext())
        {
            (await ctx.UserDevices.SingleAsync()).IpSeenAt = DateTime.UtcNow.AddDays(-91);
            await ctx.SaveChangesAsync();
        }

        await Service().RecordAsync(user, WindowsEdge, "198.51.100.2");

        await using var after = _db.CreateDbContext();
        var phone = await after.UserDevices.SingleAsync(d => d.Device.StartsWith("iPhone"));
        phone.IpAddress.Should().BeNull();
        phone.Location.Should().BeNull();
    }

    private async Task<Guid> AddUserAsync()
    {
        await using var ctx = _db.CreateDbContext();
        var user = new AppUser { Id = Guid.NewGuid(), UserName = "u@x.test", Email = "u@x.test" };
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();
        return user.Id;
    }

    [Theory]
    [InlineData(IPhone, "iPhone · Safari")]
    [InlineData(WindowsEdge, "Windows computer · Edge")]
    [InlineData("Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36", "Android phone · Chrome")]
    [InlineData("Mozilla/5.0 (iPad; CPU OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0 Mobile/15E148 Safari/604.1", "iPad · Chrome")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10.15; rv:133.0) Gecko/20100101 Firefox/133.0", "Mac · Firefox")]
    [InlineData("curl/8.9.1", null)]
    [InlineData("", null)]
    public void DeviceName_ReadsTheUserAgent(string userAgent, string? expected) =>
        DeviceName.From(userAgent).Should().Be(expected);

    [Fact]
    public async Task RecordAsync_KeepsOneRowPerDevice_AndRefreshesAtMostHourly()
    {
        var user = await AddUserAsync();

        await Service().RecordAsync(user, IPhone);
        await Service().RecordAsync(user, IPhone);
        await Service().RecordAsync(user, WindowsEdge);

        await using (var ctx = _db.CreateDbContext())
        {
            var rows = await ctx.UserDevices.ToListAsync();
            rows.Select(d => d.Device).Should().BeEquivalentTo(["iPhone · Safari", "Windows computer · Edge"]);
            rows.Single(d => d.Device.StartsWith("iPhone")).LastSeenAt = DateTime.UtcNow.AddDays(-1);
            await ctx.SaveChangesAsync();
        }

        await Service().RecordAsync(user, IPhone);

        await using var after = _db.CreateDbContext();
        (await after.UserDevices.SingleAsync(d => d.Device == "iPhone · Safari"))
            .LastSeenAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task RecordAsync_IgnoresAnUnknownAccount()
    {
        await Service().RecordAsync(Guid.NewGuid(), IPhone);

        await using var ctx = _db.CreateDbContext();
        (await ctx.UserDevices.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task TheUsersTabList_ShowsEachAccountsDevices()
    {
        var user = await AddUserAsync();
        await Service().RecordAsync(user, IPhone);
        var admin = new AdminUserService(_db, NullLogger<AdminUserService>.Instance, new FakeCurrentUserService { IsSuperUser = true });

        var listed = (await admin.GetAllUsersAsync()).Data!.Single();

        listed.Devices.Select(d => d.Device).Should().Equal("iPhone · Safari");
    }
}
