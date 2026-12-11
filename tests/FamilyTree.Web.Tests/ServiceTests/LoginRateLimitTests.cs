using System.Net;
using System.Threading.RateLimiting;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

public class LoginRateLimitTests
{
    private static DefaultHttpContext From(string address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        return context;
    }

    [Fact]
    [Trait("Category", "Regression")]
    public void OneAddressUsingUpItsAttempts_DoesNotBlockAnother()
    {
        using var limiter = PartitionedRateLimiter.Create<HttpContext, string>(LoginRateLimit.Partition);

        for (var i = 0; i < LoginRateLimit.PermitLimit; i++)
            limiter.AttemptAcquire(From("203.0.113.5")).IsAcquired.Should().BeTrue();

        limiter.AttemptAcquire(From("203.0.113.5")).IsAcquired.Should().BeFalse();
        limiter.AttemptAcquire(From("198.51.100.7")).IsAcquired.Should().BeTrue();
    }

    [Fact]
    public async Task ForwardedHeaders_TakeTheAddressTheFrontEndAdded_NotOneTheClientSent()
    {
        var context = From("10.0.0.1");
        context.Request.Headers["X-Forwarded-For"] = "192.0.2.99, 203.0.113.5:51234";
        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask, NullLoggerFactory.Instance,
            Options.Create(LoginRateLimit.ForwardedHeaders()));

        await middleware.Invoke(context);

        context.Connection.RemoteIpAddress.Should().Be(IPAddress.Parse("203.0.113.5"));
    }
}
