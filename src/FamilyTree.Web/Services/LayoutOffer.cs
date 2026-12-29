using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>What a better drawing changes, in words, for the dialog that offers it (2026-12-28). It used
/// to say only "better", and lines still crossed, so nobody could tell what had been gained.</summary>
public static class LayoutOffer
{
    public static string Describe(
        IFamilyTreeLayoutEngine shownBy, List<PersonDto> people, List<CoupleDto> couples, IReadOnlyDictionary<Guid, double> offered)
    {
        var shown = LayoutGate.Run(shownBy, people, couples, null, null).Nodes.ToDictionary(n => n.Person.Id, n => (double)n.X);
        var engine = new TimelineLayoutEngine();
        return Describe(engine.Faults(people, couples, shown), engine.Faults(people, couples, offered));
    }

    internal static string Describe((int Tangles, double FromParents) before, (int Tangles, double FromParents) after)
    {
        var fewer = before.Tangles - after.Tangles;
        var lines = fewer > 0 ? $"{fewer} fewer crossed {(fewer == 1 ? "line" : "lines")}" : null;
        var closer = after.FromParents < before.FromParents * 0.9 ? "children closer to their parents" : null;
        return (lines, closer) switch
        {
            (null, null) => "It is a little tidier overall.",
            (null, _) => "It has children closer to their parents. The number of crossed lines hasn't gone down.",
            (_, null) => $"It has {lines}.",
            _ => $"It has {lines}, and {closer}."
        };
    }
}
