namespace FamilyTree.Shared;

public static class NameList
{
    /// <summary>"Rose", "Rose and Sam", "Rose, Sam and Ann".</summary>
    public static string Join(IReadOnlyList<string> names) =>
        names.Count < 2 ? names.FirstOrDefault() ?? "" : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";
}
