using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Random;

namespace Proptastic;

/// <summary>
/// The choice sequence a try draws from. Every domain asks its source for choices, unsigned whole
/// numbers up to a bound, and for nothing else: so the choices replay a try exactly, a shrinker can
/// work on the numbers without knowing the domains, and the files keep one text for any input
/// (<c>counterexamples.choices</c> in the contract). A choice of 0 is always the simplest value a
/// domain draws: a list's end, a number's 0. It is also the handle a custom domain draws with:
/// <c>Domain(source =&gt; new Trade(source.Draw(quantities)))</c>.
/// </summary>
public sealed partial class Source
{
    /// <summary>Whether the choices are drawn afresh, from <see cref="random"/>, or read back.</summary>
    private bool afresh;

    /// <summary>Where fresh choices come from, leaning to small values and the largest.</summary>
    private SplitMix64 random;

    /// <summary>The choices a replay reads back, each clamped to the bound it's drawn under now, then 0.</summary>
    private IReadOnlyList<Choice> replayed = [];

    /// <summary>Whether it replays <see cref="replayed"/> and nothing else: they name its input.</summary>
    private bool replaying;

    /// <summary>The next of <see cref="replayed"/> to read.</summary>
    private int next;

    /// <summary>The choices drawn so far, each with its bound.</summary>
    private readonly List<Choice> drawn = [];

    /// <summary>The choices a lean wrote ahead, the next last: the flags and choices drawn next are these.</summary>
    private readonly Stack<ulong> written = new();

    /// <summary>Each draw's span, kept only on a replay the shrinker asks for.</summary>
    private Recorder? recorder;

    /// <summary>The tree of branches a replay reads back, each branch's draws from its own choices; null for a flat replay.</summary>
    private BranchReplay? branches;

    /// <summary>The draws that found an edge their domain's plain path also draws, and the plain choices.</summary>
    private readonly Forms plainly = new();

    /// <summary>The draws whose plain path drew one of their domain's edges, and the edge's choices.</summary>
    private readonly Forms edgeForms = new();

    /// <summary>Whether this draws only to check what other choices draw, so says no forms of its own.</summary>
    private bool checking;

    /// <summary>What the try drew up to what rejected it.</summary>
    private Typed? typedUntilRejected;

    private Source()
    {
    }

    /// <summary>
    /// Why a domain drawn from this source has no values, the first one said: what the property
    /// reports in place of running.
    /// </summary>
    internal string? Refusal { get; private set; }

    /// <summary>
    /// What rejected this try's input, a filter that found no value it keeps: the try is discarded,
    /// as <c>Assume</c> discards one, and counts toward giving up.
    /// </summary>
    internal string? Rejected { get; private set; }

    /// <summary>Whether its choices are drawn afresh, not read back.</summary>
    internal bool Afresh => afresh;

    /// <summary>Fresh choices from <paramref name="seed"/>: the same seed draws the same choices.</summary>
    internal static Source Random(ulong seed) => new() { afresh = true, random = new SplitMix64(seed) };

    /// <summary>
    /// Choices read back from <paramref name="choices"/>, as a saved counterexample or a corpus
    /// entry replays them. A value past the bound it's drawn under now is clamped to that bound,
    /// and every choice past the last is 0, so choices from older domains still draw an input.
    /// </summary>
    internal static Source Replay(IReadOnlyList<Choice> choices) => new() { replayed = choices, replaying = true };

    /// <summary>
    /// Choices read back as <see cref="Replay"/> reads them, for a run of steps a search over every
    /// state asks for: it takes each step as it's drawn, so where each ends is known, and may go on
    /// past the choices given (<see cref="GoOn"/>).
    /// </summary>
    internal static Source Stepwise(IReadOnlyList<Choice> choices) => new() { replayed = choices, replaying = true, IsStepwise = true };

    /// <summary>Whether steps that could all be drawn before any is taken are drawn as each is.</summary>
    internal bool IsStepwise { get; private init; }

    /// <summary>
    /// Has a run of steps that has read all it was given read one more: the flag that says it
    /// follows, then <paramref name="step"/>.
    /// </summary>
    internal void GoOn(Choice[] step)
    {
        // what was given no longer names all it draws
        replaying = false;
        (replayed, next) = ([new Choice(1, 1), .. step], 0);
    }

    /// <summary>
    /// Choices read back as <see cref="Replay"/> reads them, keeping each draw's span: what the
    /// shrinker's candidates are drawn from, so it can work on whole elements.
    /// </summary>
    internal static Source Spanned(IReadOnlyList<Choice> choices) =>
        new() { replayed = choices, recorder = new Recorder() };

    /// <summary>
    /// A tree of branches read back, keeping each draw's span: a candidate the shrinker made by
    /// changing a recursive value's shape (decision 207).
    /// </summary>
    internal static Source Branched(Branches tree) =>
        new() { recorder = new Recorder(), branches = new BranchReplay(tree) };

    /// <summary>How many choices have been drawn: where the next draw's first choice goes.</summary>
    internal int Mark => drawn.Count;

    /// <summary>The choices drawn so far, each with its bound.</summary>
    internal ChoiceSequence Choices => new(drawn);

    /// <summary>
    /// The choices that draw its input again, read from another thread while this one may still
    /// be drawing: a replay's, as they draw it again; else those drawn so far, <see cref="Copied"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">A choice was drawn as they were copied.</exception>
    internal ChoiceSequence Naming() => replaying ? new ChoiceSequence(replayed) : Copied();

    /// <summary>
    /// The choices drawn so far, copied from another thread while this one may still be drawing:
    /// refused where a choice was drawn as they were copied. Choices are only ever added.
    /// </summary>
    /// <exception cref="InvalidOperationException">A choice was drawn during the copy.</exception>
    internal ChoiceSequence Copied()
    {
        var count = drawn.Count;
        var copy = new Choice[count];
        for (var at = 0; at < count; at++)
        {
            copy[at] = drawn[at];
        }
        if (drawn.Count != count)
        {
            throw new InvalidOperationException("a choice was drawn as the choices were copied");
        }
        return new ChoiceSequence(copy);
    }

    /// <summary>The choices drawn so far, with their spans, and the other ways the draws said to draw the same values.</summary>
    internal Typed Typed => new(
        [.. drawn], recorder?.Spans(Mark) ?? Spans.None, plainly.Replaced(drawn), edgeForms.Replaced(drawn))
    {
        Kinds = KindsSoFar,
        Days = [.. days],
    };

    /// <summary>
    /// What the try drew, with its spans, up to what rejected it, if anything did: a draw goes on
    /// past a filter that gave up, but the try ended there, and the shrinker reads a rejected
    /// candidate's choices as every edition's try left them (decision 183).
    /// </summary>
    internal Typed Drew => typedUntilRejected ?? Typed;

    /// <summary>A value of <paramref name="domain"/>, drawn from this try's choices.</summary>
    /// <typeparam name="T">What the domain draws.</typeparam>
    /// <param name="domain">The domain to draw from.</param>
    /// <returns>The value.</returns>
    /// <example>
    /// <code>
    /// var ranges = Domain(source =>
    /// {
    ///     var low = source.Draw(Integers().AtLeast(0).AtMost(100));
    ///     return (Low: low, High: source.Draw(Integers().AtLeast(low).AtMost(200)));
    /// });
    /// ForAll(ranges).Check(range => Assert.True(range.Low &lt;= range.High));
    /// </code>
    /// </example>
    public T Draw<T>(Domain<T> domain)
    {
        ArgumentNullException.ThrowIfNull(domain);
        Refusal ??= domain.Refusal;
        if (Fitting is null || domain is not Search.IFitting fitting)
        {
            return domain.Draw(this);
        }
        var from = Mark;
        var value = domain.Draw(this);
        Fitting.Add(new Search.Fit(from, Mark, fitting));
        return value;
    }

    /// <summary>
    /// Where each draw of a domain that can fit a value took its choices, where a search asks
    /// (decision 71); null, and nothing kept, otherwise.
    /// </summary>
    internal List<Search.Fit>? Fitting { get; set; }

    /// <summary>A value of <paramref name="domain"/> in a span labelled <paramref name="label"/>, from <paramref name="from"/>, the next choice unless said.</summary>
    internal T Draw<T>(Domain<T> domain, Label label, int? from = null)
    {
        if (label == Label.Draw)
        {
            Drawing();
        }
        var span = Open(label, from);
        try
        {
            return Draw(domain);
        }
        finally
        {
            Close(span);
        }
    }

    /// <summary>
    /// Opens a span labelled <paramref name="label"/> at <paramref name="from"/>, the next choice
    /// unless said, inside the span open now: what <see cref="Close"/> ends. A source that keeps no
    /// spans gives none, which closes as nothing.
    /// </summary>
    internal int? Open(Label label, int? from = null)
    {
        var at = from ?? Mark;
        var span = recorder?.Open(label, at);
        if (span is { } opened)
        {
            HoleAt(opened, label, at);
            if (label == Label.Branch)
            {
                branches?.Opened(opened);
            }
        }
        return span;
    }

    /// <summary>Ends <paramref name="span"/>, which <see cref="Open"/> gave, after the last choice drawn.</summary>
    internal void Close(int? span)
    {
        if (span is { } open)
        {
            recorder?.Close(open, Mark);
            HoleClosed();
            // a source that replays branches records too: Branching makes it with both
            branches?.Closed(recorder!.IsClosed);
        }
    }

    /// <summary>
    /// Says that the edge drawn from <paramref name="from"/> on is what its domain's plain path
    /// draws from <paramref name="drawing"/>, which <see cref="Checked"/> gave: so shrinking orders
    /// it by that value, and can go on from there to a smaller one.
    /// </summary>
    internal void Plainly(int from, Choice[]? drawing)
    {
        if (drawing is not null)
        {
            plainly.Said(from, Mark, drawing);
        }
    }

    /// <summary>
    /// Says that the value its domain's plain path drew from <paramref name="from"/> on is one of
    /// its edges, which <paramref name="drawing"/> draws: so shrinking can go on among the edges.
    /// </summary>
    internal void AsEdge(int from, Choice[]? drawing)
    {
        if (drawing is not null)
        {
            edgeForms.Said(from, Mark, drawing);
        }
    }

    /// <summary>
    /// The choices <paramref name="domain"/> draws <paramref name="value"/> from, each with its
    /// bound, if <paramref name="from"/> draws it: checked by drawing it, so choices that draw
    /// anything else, or none, say nothing. Null while this source is itself checking.
    /// </summary>
    internal Choice[]? Checked<T>(Domain<T> domain, T value, IReadOnlyList<ulong>? from)
    {
        if (from is null || checking)
        {
            return null;
        }
        var check = Replay([.. from.Select(choice => new Choice(choice, ulong.MaxValue))]);
        check.checking = true;
        return EqualityComparer<T>.Default.Equals(domain.Draw(check), value) ? [.. check.drawn] : null;
    }

    /// <summary>Discards this try, <paramref name="by"/> saying what rejected it; the first said is kept, and what the try drew up to it.</summary>
    internal void Reject(string by)
    {
        if (Rejected is null)
        {
            typedUntilRejected = Typed;
        }
        Rejected ??= by;
    }

    /// <summary>Stops the run, <paramref name="reason"/> saying why, as a domain's refusal would. The first said is kept.</summary>
    internal void Stop(string reason) => Refusal ??= reason;
}
