using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// What a law's later draws are drawn from (decision 171): the choices and hints each earlier draw
/// took, and the hints a replay hands its leaves.
/// </summary>
public sealed partial class Source
{
    /// <summary>
    /// The hints a value's leaves took, replayed for a law's later draws, then a near draw's hint:
    /// each for the first leaf drawn that has a neighbour of what it drew.
    /// </summary>
    private ulong[] hints = [];

    /// <summary>How many of <see cref="hints"/> leaves have taken.</summary>
    private int hinted;

    /// <summary>What each of a law's draws took, by the draw, for the draws after it.</summary>
    private readonly Dictionary<object, Drawn> remembered = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Choices read back as <see cref="Replay"/> reads them, with
    /// <paramref name="drawn"/>'s hints for the leaves that have a neighbour of what they drew, in
    /// order.
    /// </summary>
    internal static Source Hinted(Drawn drawn) => new() { replayed = drawn.Choices, hints = drawn.Hints };

    /// <summary>The next hint, for a leaf that has a neighbour of what it drew, if one is left: which neighbour it draws.</summary>
    internal ulong? Hint => hinted < hints.Length ? hints[hinted] : null;

    /// <summary>Says a leaf took the hint, drawing the neighbour it says.</summary>
    internal void TookHint() => hinted++;

    /// <summary>Whether leaves took every hint, the last too.</summary>
    internal bool TookEveryHint => hinted == hints.Length;

    /// <summary>The choices drawn since <paramref name="mark"/>.</summary>
    internal Choice[] Since(int mark) => [.. drawn.Skip(mark)];

    /// <summary>Keeps what the draw <paramref name="draw"/> took, for the draws after it.</summary>
    internal void Remember(object draw, Drawn took) => remembered[draw] = took;

    /// <summary>What the draw <paramref name="draw"/> took; null where it hasn't drawn on this source.</summary>
    internal Drawn? Remembered(object draw) => remembered.GetValueOrDefault(draw);

    /// <summary>
    /// <paramref name="domain"/>'s value drawn again from <paramref name="from"/>, a replay of its
    /// own: it takes none of this try's choices.
    /// </summary>
    internal static T Again<T>(Domain<T> domain, Drawn from) => Hinted(from).Draw(domain);
}

/// <summary>What a law's value was drawn from: the choices it took and the hints its leaves took, in order.</summary>
internal sealed record Drawn(Choice[] Choices, ulong[] Hints)
{
    /// <summary>These, with <paramref name="hint"/> after the hints: for a near draw's leaf to take.</summary>
    internal Drawn Hinted(ulong hint) => this with { Hints = [.. Hints, hint] };

    /// <summary>These, with the choice at <paramref name="at"/> made <paramref name="value"/>, the hints kept.</summary>
    internal Drawn Moved(int at, ulong value) => this with { Choices = ChoiceLists.With(Choices, at, value) };
}
