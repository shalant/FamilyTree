using System.Net;
using System.Net.Sockets;
using System.Text.Json.Serialization;
using FamilyTree.Core.Services;

namespace FamilyTree.Web.Services;

// The town an address is in, from ipwho.is (free, no key; 1,000 lookups a day). The address
// leaves the site, which Privacy.razor says. Addresses on a home or office network are never sent.
public class IpWhoIsLocator(HttpClient http) : IIpLocator
{
    public async Task<string?> LocateAsync(string ipAddress, CancellationToken ct = default)
    {
        if (!IPAddress.TryParse(ipAddress, out var address) || !IsPublic(address)) return null;

        var answer = await http.GetFromJsonAsync<Answer>($"https://ipwho.is/{address}", ct);
        if (answer is not { Success: true }) return null;

        var place = string.Join(", ", new[] { answer.City, answer.Region, answer.Country }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        return place.Length > 0 ? place : null;
    }

    internal static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return false;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal);

        var b = address.GetAddressBytes();
        return !(b[0] is 10 or 0
            || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254));
    }

    private sealed record Answer(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("city")] string? City,
        [property: JsonPropertyName("region")] string? Region,
        [property: JsonPropertyName("country")] string? Country);
}
