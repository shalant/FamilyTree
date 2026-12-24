namespace FamilyTree.Shared.Enums;

/// <summary>Kinds of life event (2026-12-24). Births, deaths and marriages are deliberately not
/// here: they already live on the person and the marriage, and storing a fact twice lets the two
/// copies disagree. Saved by name, so reordering is safe and renaming is not.</summary>
public enum LifeEventType
{
    Move,
    MilitaryService,
    Graduation,
    BarBatMitzvah,
    Work,
    Other,
}
