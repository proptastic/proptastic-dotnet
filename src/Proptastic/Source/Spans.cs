using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>
/// Where each draw starts and ends in a try's choices, nested as the draws were: a list's span
/// holds its elements' spans, a record's its fields'. So the shrinker can work on a whole element
/// wherever its choices are, not only on runs of choices it guesses at. Only a replay the shrinker
/// asks for keeps them, and no file does: a replay works them out again from the draws.
/// </summary>
internal sealed class Spans
{
    /// <summary>
    /// One span: its label, its first choice, the place past its last (null while it's open), and
    /// the span it's inside.
    /// </summary>
    internal sealed record Span(Label Label, int From, int? To, int? Parent);

    internal static readonly Spans None = new([], 0);

    private readonly IReadOnlyList<Span> spans;

    /// <summary>Where a span left open ends: past the last choice drawn.</summary>
    private readonly int end;

    internal Spans(IReadOnlyList<Span> spans, int end)
    {
        this.spans = spans;
        this.end = end;
    }

    internal int Count => spans.Count;

    /// <summary>The place of the span's first choice.</summary>
    internal int From(int span) => spans[span].From;

    /// <summary>The place just past the span's last choice: <c>From</c> when it holds none.</summary>
    internal int To(int span) => spans[span].To ?? end;

    /// <summary>How many choices the span holds.</summary>
    internal int Length(int span) => To(span) - From(span);

    /// <summary>What kind of draw the span is.</summary>
    internal Label LabelOf(int span) => spans[span].Label;

    /// <summary>The span it's inside, null for one outside any.</summary>
    internal int? Parent(int span) => spans[span].Parent;

    /// <summary>How many spans it's inside: 0 for one outside any.</summary>
    internal int Depth(int span)
    {
        var depth = 0;
        for (var inner = spans[span].Parent; inner is { } outer; inner = spans[outer].Parent)
        {
            depth++;
        }
        return depth;
    }

    /// <summary>
    /// The spans labelled one of <paramref name="kinds"/> drawn straight inside
    /// <paramref name="parent"/>, or outside any span where it's null, in the order drawn.
    /// </summary>
    internal List<int> Inside(int? parent, params Label[] kinds)
    {
        var first = parent is { } outer ? outer + 1 : 0;
        return [.. Enumerable.Range(first, Count - first)
            .Where(span => spans[span].Parent == parent && kinds.Contains(LabelOf(span)))];
    }

    /// <summary>The innermost span labelled one of <paramref name="kinds"/> that holds the choice at <paramref name="at"/>.</summary>
    internal int? Innermost(int at, params Label[] kinds)
    {
        for (var span = Count - 1; span >= 0; span--)
        {
            if (From(span) <= at && at < To(span) && kinds.Contains(LabelOf(span)))
            {
                return span;
            }
        }
        return null;
    }

    /// <summary>
    /// As the contract writes a span tree: each span its label and <c>[from,to)</c>, the spans
    /// inside it in braces, siblings apart by one space.
    /// </summary>
    internal string Text
    {
        get
        {
            var text = new StringBuilder();
            var span = 0;
            while (span < Count)
            {
                if (text.Length > 0)
                {
                    text.Append(' ');
                }
                span = Write(text, span);
            }
            return text.ToString();
        }
    }

    /// <summary>Writes <paramref name="span"/> and the spans inside it, which follow it: the place past them.</summary>
    private int Write(StringBuilder text, int span)
    {
        text.Append(CultureInfo.InvariantCulture, $"{LabelOf(span).Text()}[{From(span)},{To(span)})");
        var inner = span + 1;
        while (inner < Count && spans[inner].Parent == span)
        {
            text.Append(inner == span + 1 ? '{' : ' ');
            inner = Write(text, inner);
        }
        if (inner > span + 1)
        {
            text.Append('}');
        }
        return inner;
    }
}

/// <summary>The spans a replay records as its draws open and close them.</summary>
internal sealed class Recorder
{
    private readonly List<Spans.Span> spans = [];
    private int? innermost;

    /// <summary>Opens a span labelled <paramref name="label"/> at the choice <paramref name="from"/>, inside the span open now.</summary>
    internal int Open(Label label, int from)
    {
        spans.Add(new Spans.Span(label, from, null, innermost));
        innermost = spans.Count - 1;
        return spans.Count - 1;
    }

    /// <summary>
    /// Ends <paramref name="span"/> at <paramref name="at"/>, the place past the last choice drawn,
    /// and any span inside it that a draw cut short left open.
    /// </summary>
    internal void Close(int span, int at)
    {
        while (innermost is { } open)
        {
            spans[open] = spans[open] with { To = at };
            innermost = spans[open].Parent;
            if (open == span)
            {
                break;
            }
        }
    }

    /// <summary>How many spans <paramref name="span"/> is inside.</summary>
    internal int Depth(int span) => Spans(0).Depth(span);

    /// <summary>Whether <paramref name="span"/> has ended.</summary>
    internal bool IsClosed(int span) => spans[span].To is not null;

    /// <summary>The spans so far, each still open ending at <paramref name="end"/>.</summary>
    internal Spans Spans(int end) => new([.. spans], end);
}
