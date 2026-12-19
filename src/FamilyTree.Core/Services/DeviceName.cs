namespace FamilyTree.Core.Services;

// Turns a browser's User-Agent into a label such as "iPhone · Safari". Order matters: browsers
// name each other in their strings (Edge says Chrome, Chrome says Safari, Android says Linux).
// An iPad's Safari asks for desktop sites by default and so reads as a Mac; nothing in the
// string tells them apart.
public static class DeviceName
{
    public static string? From(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return null;

        bool Has(string token) => userAgent.Contains(token, StringComparison.OrdinalIgnoreCase);

        var device =
            Has("iPhone") ? "iPhone" :
            Has("iPad") ? "iPad" :
            Has("Android") ? (Has("Mobile") ? "Android phone" : "Android tablet") :
            Has("Windows") ? "Windows computer" :
            Has("Macintosh") ? "Mac" :
            Has("CrOS") ? "Chromebook" :
            Has("Linux") ? "Linux computer" : null;
        if (device is null) return null;    // scripts, crawlers and uptime checks

        var browser =
            Has("Edg/") || Has("EdgiOS") || Has("EdgA/") ? "Edge" :
            Has("SamsungBrowser") ? "Samsung Internet" :
            Has("FBAN") || Has("FBAV") ? "Facebook app" :
            Has("Instagram") ? "Instagram app" :
            Has("GSA/") ? "Google app" :
            Has("Firefox") || Has("FxiOS") ? "Firefox" :
            Has("OPR/") ? "Opera" :
            Has("Chrome") || Has("CriOS") ? "Chrome" :
            Has("Safari") ? "Safari" : "other browser";

        return $"{device} · {browser}";
    }
}
