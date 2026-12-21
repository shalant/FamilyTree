using Microsoft.Extensions.Logging;

namespace FamilyTree.Core.Services;

/// <summary>
/// Log event ids that Admin > Problems listens for on top of errors. A photo whose file has
/// gone from storage is a data problem for the site owner to fix (re-upload or clear it), not a
/// crash: it is logged once, as a warning that names the owner, and sends no email.
/// </summary>
public static class MediaEvents
{
    public static readonly EventId FileMissing = new(7001, "MediaFileMissing");
}
