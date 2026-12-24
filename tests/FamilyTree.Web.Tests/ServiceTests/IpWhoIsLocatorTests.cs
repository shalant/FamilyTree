using System.Net;
using FamilyTree.Web.Services;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

public class IpWhoIsLocatorTests
{
    private sealed class Canned(string json) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.20.0.1")]
    [InlineData("192.168.1.20")]
    [InlineData("::ffff:192.168.1.20")]
    [InlineData("not an address")]
    public async Task HomeAndOfficeAddressesAreNeverSent(string address)
    {
        var handler = new Canned("{}");

        Assert.Null(await new IpWhoIsLocator(new HttpClient(handler)).LocateAsync(address));
        Assert.Empty(handler.Asked);
    }

    [Fact]
    public async Task APublicAddressGivesItsTown_AndARefusalGivesNothing()
    {
        var found = new Canned("""{"success":true,"city":"Springfield","region":"Illinois","country":"United States"}""");
        var refused = new Canned("""{"success":false,"message":"Reserved range"}""");

        Assert.Equal("Springfield, Illinois, United States",
            await new IpWhoIsLocator(new HttpClient(found)).LocateAsync("203.0.113.7"));
        Assert.Equal("https://ipwho.is/203.0.113.7", found.Asked.Single().ToString());
        Assert.Null(await new IpWhoIsLocator(new HttpClient(refused)).LocateAsync("203.0.113.7"));
    }
}
