namespace FamilyTree.Core.Models;

// Which devices an account has opened the app on, one row per kind (DeviceName). Only the short
// label is kept, never the raw user agent or the network address.
public class UserDevice
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Device { get; set; }
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
}
