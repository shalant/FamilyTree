using System.Net;

namespace FamilyTree.Core.Services;

/// <summary>The email Admin › Users sends with a registration invite link.</summary>
public static class UserInviteEmailBuilder
{
    public static string Build(string inviterName, string registerLink, int expiresInDays)
    {
        var safeInviter = WebUtility.HtmlEncode(inviterName);
        var safeLink = WebUtility.HtmlEncode(registerLink);
        // The greeting uses a first name; an account with only an address has none to use.
        var safeFirst = inviterName.Contains('@') ? "Your family" : WebUtility.HtmlEncode(inviterName.Trim().Split(' ')[0]);
        var expiry = expiresInDays == 1 ? "1 day" : $"{expiresInDays} days";

        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
            <body style="margin:0;padding:0;background:#f0ede8;font-family:Georgia,'Times New Roman',serif;">
              <table width="100%" cellpadding="0" cellspacing="0" style="background:#f0ede8;padding:40px 16px;">
                <tr><td align="center">
                  <table width="100%" style="max-width:520px;" cellpadding="0" cellspacing="0">

                    <!-- Header: the welcome screen's leaves and hills, drawn with rounded boxes because
                         mail clients drop SVG and often block images. -->
                    <tr>
                      <td style="background:#ffffff;border-radius:22px 22px 0 0;padding:30px 32px 0;text-align:center;">
                        <div style="font-family:Georgia,serif;font-size:26px;font-weight:700;color:#1b4332;letter-spacing:0.5px;">
                          ArborKin
                        </div>
                        <div style="margin-top:18px;line-height:0;">
                          <span style="display:inline-block;width:20px;height:20px;background:#47703f;border-radius:100% 0 100% 0;margin:0 26px 0 0;"></span>
                          <span style="display:inline-block;width:28px;height:28px;background:#dfa53f;border-radius:100% 0 100% 0;margin:0 26px 8px;"></span>
                          <span style="display:inline-block;width:20px;height:20px;background:#c5793d;border-radius:100% 0 100% 0;margin:0 0 0 26px;"></span>
                        </div>
                        <div style="height:38px;margin-top:6px;background:#d5f0e0;border-radius:35% 65% 0 0 / 100% 100% 0 0;font-size:0;">&nbsp;</div>
                        <div style="background:#d5f0e0;font-size:0;line-height:0;">
                          <div style="height:22px;background:#b4e4c8;border-radius:72% 28% 0 0 / 100% 100% 0 0;">&nbsp;</div>
                        </div>
                      </td>
                    </tr>

                    <!-- Body -->
                    <tr>
                      <td style="background:#ffffff;border-radius:0 0 22px 22px;padding:26px 32px 32px;">

                        <h1 style="margin:0 0 16px;font-family:Georgia,serif;font-style:italic;font-size:24px;font-weight:700;color:#1b4332;text-align:center;line-height:1.35;">
                          Hello.<br/>{safeFirst} saved you a place.
                        </h1>

                        <p style="margin:0 0 20px;font-size:15px;color:#3d3d3a;text-align:center;line-height:1.7;">
                          {safeInviter} has invited you to join the family tree: a private place
                          where the family keeps its people, photos and stories together.
                        </p>

                        <!-- CTA button -->
                        <div style="text-align:center;margin:26px 0 8px;">
                          <a href="{safeLink}"
                             style="display:inline-block;background:#216e4a;color:#ffffff;text-decoration:none;
                                    font-family:'Segoe UI',Helvetica,Arial,sans-serif;font-size:16px;font-weight:600;
                                    padding:15px 34px;border-radius:999px;white-space:nowrap;">
                            Come and see them&nbsp;→
                          </a>
                        </div>

                        <p style="margin:24px 0 0;font-size:12px;color:#7a7a75;text-align:center;line-height:1.6;">
                          This link works for {expiry} and only once.<br>
                          Button not working? Copy and paste this link into your browser:<br>
                          <a href="{safeLink}" style="color:#0F6E56;word-break:break-all;">{safeLink}</a>
                        </p>
                      </td>
                    </tr>

                    <!-- Footer -->
                    <tr>
                      <td style="padding:18px 32px 0;text-align:center;">
                        <p style="margin:0;font-size:12px;color:#6b6b66;line-height:1.6;">
                          Private to your family. Nothing to install.
                        </p>
                      </td>
                    </tr>

                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }
}
