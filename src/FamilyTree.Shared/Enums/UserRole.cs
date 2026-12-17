namespace FamilyTree.Shared.Enums;

/// <summary>
/// What an account may change in its family (2026-12-16). The super-user is separate
/// (<c>AppUser.IsSuperUser</c>) and may do everything everywhere.
/// </summary>
public enum UserRole
{
    /// <summary>Their own linked record and what they uploaded; may add people and links.</summary>
    Member = 0,
    /// <summary>Also edits anyone in the family, and adds, ends or removes relationships.
    /// May not delete or restore people, moderate stories, or open Admin.</summary>
    Editor = 1,
    /// <summary>Everything in the family, including deleting and moderation.</summary>
    Admin = 2,
}
