namespace FamilyTree.Core.Models;

// Which devices an account has opened the app on, one row per kind (DeviceName). The raw user
// agent is never kept. The latest network address and the town it maps to are kept for
// KeepAddressFor, shown to the super-user only (the owner's choice, 2026-12-24; Privacy.razor
// says so, so change it with this).
public class UserDevice
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Device { get; set; }
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public string? IpAddress { get; set; }
    public string? Location { get; set; }
    public DateTime? IpSeenAt { get; set; }

    public static readonly TimeSpan KeepAddressFor = TimeSpan.FromDays(90);
}
