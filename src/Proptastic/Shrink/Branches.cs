using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// A try's choices as the tree its branches make: what each branch drew itself, and the branches
/// inside it (decision 207). In a flat sequence a tree's height, one lower, moves every later
/// choice to another draw; here each branch keeps its own, so the tree can change shape and stay
/// the tree it was.
/// </summary>
internal sealed class Branches : IEquatable<Branches>
{
    /// <summary>Where <see cref="Parts"/> has what no branch drew.</summary>
    internal const int Top = 0;

    private Branches(IReadOnlyList<Part> parts) => Parts = parts;

    /// <summary>What's drawn outside any branch, then each branch, in the order they opened.</summary>
    internal IReadOnlyList<Part> Parts { get; }

    /// <summary>What one branch drew, or what no branch did: the choices drawn outside the branches in it, and the parts drawn straight inside it, in order.</summary>
    internal sealed record Part(Choice[] Own, int[] Inner)
    {
        internal static readonly Part Nothing = new([], []);

        public bool Equals(Part? other) =>
            other is not null && Own.AsSpan().SequenceEqual(other.Own) && Inner.AsSpan().SequenceEqual(other.Inner);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            Array.ForEach(Own, choice => hash.Add(choice));
            Array.ForEach(Inner, part => hash.Add(part));
            return hash.ToHashCode();
        }
    }

    /// <summary>Whether <paramref name="drawn"/> drew a recursive value, so has branches.</summary>
    internal static bool Applies(Typed drawn) =>
        Enumerable.Range(0, drawn.Spans.Count).Any(span => drawn.Spans.LabelOf(span) == Label.Branch);

    /// <summary>The branches of <paramref name="drawn"/>, by its spans; null where it drew no recursive value.</summary>
    internal static Branches? Of(Typed drawn)
    {
        var spans = drawn.Spans;
        int[] branches = [.. Enumerable.Range(0, spans.Count).Where(span => spans.LabelOf(span) == Label.Branch)];
        if (branches.Length == 0)
        {
            return null;
        }
        var inner = Enumerable.Range(0, branches.Length + 1).Select(_ => new List<int>()).ToList();
        var holder = new int[drawn.Choices.Length];
        for (var part = 1; part <= branches.Length; part++)
        {
            var span = branches[part - 1];
            inner[PartOf(spans.Parent(span), spans, branches)].Add(part);
            // A branch opens after the one it's in, so the innermost is written last.
            Array.Fill(holder, part, spans.From(span), Math.Min(spans.To(span), holder.Length) - spans.From(span));
        }
        return new Branches([.. Enumerable.Range(0, branches.Length + 1).Select(part =>
            new Part([.. drawn.Choices.Where((_, at) => holder[at] == part)], [.. inner[part]]))]);
    }

    /// <summary>The part whose branch holds <paramref name="span"/>, itself where it is one; <see cref="Top"/> where none does.</summary>
    private static int PartOf(int? span, Spans spans, int[] branches)
    {
        for (var at = span; at is { } open; at = spans.Parent(open))
        {
            if (spans.LabelOf(open) == Label.Branch)
            {
                return Array.BinarySearch(branches, open) + 1;
            }
        }
        return Top;
    }

    /// <summary>The part <paramref name="part"/> is straight inside; <see cref="Top"/> for a branch in no other.</summary>
    internal int Outer(int part)
    {
        for (var each = 0; each < Parts.Count; each++)
        {
            if (Parts[each].Inner.Contains(part))
            {
                return each;
            }
        }
        return Top;
    }

    /// <summary>Every branch inside <paramref name="part"/>, at any depth, each before those in it.</summary>
    internal List<int> Inside(int part) => [.. Parts[part].Inner.SelectMany(each => (int[])[each, .. Inside(each)])];

    /// <summary>These, with <paramref name="part"/>'s own choice at <paramref name="at"/> made <paramref name="value"/>.</summary>
    internal Branches With(int part, int at, ulong value)
    {
        var parts = Parts.ToArray();
        parts[part] = parts[part] with { Own = ChoiceLists.With(parts[part].Own, at, value) };
        return new Branches(parts);
    }

    /// <summary>These, with the branch <paramref name="inner"/> where the branch <paramref name="outer"/> was.</summary>
    internal Branches Replaced(int outer, int inner) =>
        new([.. Parts.Select(part => part with { Inner = [.. part.Inner.Select(each => each == outer ? inner : each)] })]);

    /// <summary>Whether the choice at <paramref name="at"/> of <paramref name="part"/> is a flag; else a number, or an edge's.</summary>
    internal bool Flag(int part, int at) => Parts[part].Own[at].Bound == 1;

    /// <summary>Where <paramref name="part"/>'s own choices have a number, one with more than two values.</summary>
    internal IEnumerable<int> Numbers(int part)
    {
        var own = Parts[part].Own;
        return Enumerable.Range(0, own.Length).Where(at => !IsFlag(own[at].Bound));
    }

    /// <summary>Whether a choice under <paramref name="bound"/> is a flag's, or an edge's: one of 0 or 1.</summary>
    internal static bool IsFlag(ulong bound) => bound <= 1;

    public bool Equals(Branches? other) => other is not null && Parts.SequenceEqual(other.Parts);

    public override bool Equals(object? obj) => Equals(obj as Branches);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var part in Parts)
        {
            hash.Add(part);
        }
        return hash.ToHashCode();
    }
}

/// <summary>
/// <see cref="Branches"/> read back as a source's draws ask: a branch the replay opens reads the
/// next branch inside the one it was in, and a draw the next choice there of its kind, a flag or a
/// number. What there's none left of is 0, a value's simplest.
/// </summary>
internal sealed class BranchReplay(Branches tree)
{
    /// <summary>A branch open now: its span, null for the top, its part, and how far it's read.</summary>
    private sealed class Open(int? span, Branches.Part part)
    {
        internal int? Span { get; } = span;

        internal Branches.Part Part { get; } = part;

        internal int At { get; set; }

        internal int Branch { get; set; }
    }

    private readonly List<Open> open = [new Open(null, tree.Parts[Branches.Top])];

    private Open Innermost => open[^1];

    /// <summary>A branch opened, its span <paramref name="span"/>.</summary>
    internal void Opened(int span)
    {
        var within = Innermost;
        var part = within.Branch < within.Part.Inner.Length ? tree.Parts[within.Part.Inner[within.Branch]] : Branches.Part.Nothing;
        within.Branch++;
        open.Add(new Open(span, part));
    }

    /// <summary>The branches whose spans have ended, closed.</summary>
    internal void Closed(Func<int, bool> ended)
    {
        while (open.Count > 1 && Innermost.Span is { } span && ended(span))
        {
            open.RemoveAt(open.Count - 1);
        }
    }

    /// <summary>The next choice of a draw up to <paramref name="bound"/>: the next of the open branch's own of its kind, else 0.</summary>
    internal ulong Next(ulong bound)
    {
        var now = Innermost;
        var own = now.Part.Own;
        for (var at = now.At; at < own.Length; at++)
        {
            if (Branches.IsFlag(own[at].Bound) == Branches.IsFlag(bound))
            {
                now.At = at + 1;
                return Math.Min(own[at].Value, bound);
            }
        }
        return 0;
    }
}
