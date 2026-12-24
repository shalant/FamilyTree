using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

/// <summary>A short note to the site owner. Never throws and never holds up what it reports.</summary>
public static class OwnerMail
{
    public static async Task SendAsync(IEmailSender email, IConfiguration config, ILogger logger, string subject, string text)
    {
        var to = config["SuperUser:Email"];
        if (string.IsNullOrWhiteSpace(to)) return;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await email.SendAsync(to, subject.ReplaceLineEndings(" "), $"<p>{WebUtility.HtmlEncode(text)}</p>", cts.Token);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not email the site owner: {Subject}", subject);
        }
    }
}
