using System.Collections.Generic;
using Proptastic.Choices;
using Proptastic.Random;

namespace Proptastic;

/// <summary>
/// A part of a replay to draw afresh: the span labelled <paramref name="Label"/>,
/// <paramref name="Depth"/> spans deep, that opens at the replay's choice <paramref name="From"/>
/// and ends before its choice <paramref name="To"/>, drawn from a stream of its own,
/// <paramref name="Seed"/>'s, or as the simplest value it draws, every choice 0, where there's no
/// seed.
/// </summary>
internal sealed record Hole(int From, int To, Label Label, int Depth, ulong? Seed);

// A replay with parts drawn afresh: each part a span the replay opens, its choices drawn at
// random in place of the ones it read, the replay going on after them as before. So the explain
// phase can ask whether a draw, or a part of a value, mattered (decisions 60 and 192), with
// everything else held as shrinking left it, however many choices the part drawn afresh takes.
// A plain comment, as the public reference shows the type's own summary, in Source.cs.
public sealed partial class Source
{
    /// <summary>The parts still to draw afresh.</summary>
    private List<Hole> holes = [];

    /// <summary>The part being drawn afresh: its span, where the replay goes on once it ends, and the replay's choices.</summary>
    private (int Span, int Resume, IReadOnlyList<Choice> Choices)? inside;

    /// <summary>
    /// <paramref name="choices"/> read back as <see cref="Spanned"/> reads them, but each of
    /// <paramref name="parts"/> drawn afresh where its span opens.
    /// </summary>
    internal static Source Holed(IReadOnlyList<Choice> choices, IEnumerable<Hole> parts)
    {
        var source = Spanned(choices);
        source.holes = [.. parts];
        return source;
    }

    /// <summary>
    /// Starts drawing afresh if <paramref name="span"/>, labelled <paramref name="label"/> and
    /// opening at the choice <paramref name="from"/>, is one of the holes: from where it opens.
    /// </summary>
    private void HoleAt(int span, Label label, int from)
    {
        if (holes.Count == 0 || inside is not null || afresh || recorder is null)
        {
            return;
        }
        // The replay reads its choice next as the draw's Mark: so from is the replay's choice this
        // far back from it.
        var at = next + from - Mark;
        var depth = recorder.Depth(span);
        var place = holes.FindIndex(hole => hole.From == at && hole.Label == label && hole.Depth == depth);
        if (place < 0)
        {
            return;
        }
        var hole = holes[place];
        holes.RemoveAt(place);
        inside = (span, hole.To, replayed);
        (afresh, replayed, next) = (hole.Seed is not null, [], 0);
        random = new SplitMix64(hole.Seed ?? 0);
    }

    /// <summary>Goes back to the replay, after the part's own choices, once the part drawn afresh ends.</summary>
    private void HoleClosed()
    {
        if (inside is not { } part || recorder?.IsClosed(part.Span) != true)
        {
            return;
        }
        (afresh, replayed, next) = (false, part.Choices, part.Resume);
        inside = null;
        written.Clear();
    }
}
