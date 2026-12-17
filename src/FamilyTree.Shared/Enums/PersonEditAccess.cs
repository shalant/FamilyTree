namespace FamilyTree.Shared.Enums;

public enum PersonEditAccess
{
    None,
    /// <summary>Their own record: everything but family links and deleting.</summary>
    OwnDetails,
    /// <summary>An Editor: every field and family link, but not deleting (2026-12-16).</summary>
    AllDetails,
    Full,
}
