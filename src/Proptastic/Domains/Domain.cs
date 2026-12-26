using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// What a property draws its values from: each value made of choices from the try's
/// <see cref="Source"/>, so the same choices draw the same value, and a choice of 0 draws the
/// simplest.
/// </summary>
/// <typeparam name="T">What the domain draws.</typeparam>
public abstract partial class Domain<T>
{
    /// <summary>A value, drawn from <paramref name="source"/>'s choices and nothing else.</summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The value.</returns>
    public abstract T Draw(Source source);

    /// <summary>
    /// Why the domain has no values, where it can say before drawing; null when it has some, or
    /// can't tell, as a domain of your own can't.
    /// </summary>
    internal virtual string? Refusal => null;

    /// <summary>The name the domain gives its draw; null when it gives none.</summary>
    internal virtual string? Name => null;

    /// <summary>
    /// How many cases the domain draws, as steps given as values: each a step to pick from as a
    /// stateful property's default tries count them (decision 185). One unless the domain says.
    /// </summary>
    internal virtual int Cases => 1;

    /// <summary>
    /// The domain's structure, whose fingerprint marks a corpus entry stale when it changes: the
    /// factories, their bounds and sizes, and how they nest, <c>Lists(Integers()[0,9])[0,100]</c>.
    /// A function given to <c>Map</c> or <c>Domain</c> shows only as its place, never its code, so
    /// editing one keeps the fingerprint. A domain of your own is its type's name.
    /// </summary>
    internal virtual string Shape => GetType().ToString();

    /// <summary>
    /// The choices that draw <paramref name="value"/> with no edge; null where the domain can't
    /// draw it so, or can't say (decision 80).
    /// </summary>
    internal virtual IReadOnlyList<ulong>? PlainChoices(T value) => null;

    /// <summary>
    /// Each value passed through <paramref name="transform"/>. It draws as this domain does, so it
    /// shrinks as this domain does.
    /// </summary>
    /// <typeparam name="TMapped">What the transform makes.</typeparam>
    /// <param name="transform">What to make of each value.</param>
    /// <returns>The mapped domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Integers().Map(n => (long)n * 2))
    ///     .Check(even => Assert.Equal(0, even % 2));
    /// </code>
    /// </example>
    public Domain<TMapped> Map<TMapped>(Func<T, TMapped> transform) =>
        new Mapped<T, TMapped>(this, transform);

    /// <summary>
    /// Only the values that pass <paramref name="keep"/>. A try that can't find one within 100
    /// draws is discarded, as <c>Assume</c> discards it, and counts toward giving up.
    /// </summary>
    /// <param name="keep">Whether to keep a value.</param>
    /// <returns>The filtered domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Integers().Filter(n => n % 2 == 0))
    ///     .Check(even => Assert.Equal(0, even % 2));
    /// </code>
    /// </example>
    public Domain<T> Filter(Func<T, bool> keep) => new Filtered<T>(this, keep, ("a filter", ".Filter(…)"));

    /// <summary>
    /// This domain without <paramref name="values"/>, each told apart by <c>Equals</c>:
    /// <c>Integers().Excluding(0)</c>, <c>Elements("buy", "sell", "hold").Excluding("hold")</c>. A
    /// value the domain can't draw is no matter. Whole numbers and <c>Elements(…)</c> step over the
    /// values by their index, so none is ever drawn and a shrink never lands on one; any other
    /// domain rejects one as <see cref="Filter"/> does. Say a domain's bounds first: what this
    /// returns is a plain domain.
    /// </summary>
    /// <param name="values">The values left out.</param>
    /// <returns>The domain without them.</returns>
    /// <example>
    /// <code>
    /// ForAll(Integers().Excluding(0))
    ///     .Check(n => Assert.Equal(1, n / n));
    /// </code>
    /// </example>
    public Domain<T> Excluding(params T[] values) => Without(values);

    /// <summary>
    /// This domain without <paramref name="values"/>, as <see cref="Excluding"/> says: a domain
    /// that steps over values returns itself without them. <see cref="Excluding"/> isn't virtual,
    /// as a domain's own returns its own type, which .NET Standard 2.1's runtimes, Unity's, can't
    /// override with.
    /// </summary>
    private protected virtual Domain<T> Without(T[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var excluded = values.ToHashSet();
        return new Filtered<T>(this, value => !excluded.Contains(value), (".Excluding(…)", $".Excluding({excluded.Count})"));
    }

    /// <summary>
    /// A value from the domain that this one's value picks, for when one value decides another's
    /// domain: <c>Integers().AtLeast(0).AtMost(9).FlatMap(n =&gt; Lists(Booleans()).OfSize(n))</c>.
    /// </summary>
    /// <typeparam name="TPicked">What the picked domain draws.</typeparam>
    /// <param name="pick">The domain each value picks.</param>
    /// <returns>The dependent domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Integers().AtLeast(0).AtMost(9).FlatMap(n => Lists(Booleans()).OfSize(n)))
    ///     .Check(flags => Assert.InRange(flags.Count, 0, 9));
    /// </code>
    /// </example>
    public Domain<TPicked> FlatMap<TPicked>(Func<T, Domain<TPicked>> pick) =>
        new FlatMapped<T, TPicked>(this, pick);

    /// <summary>
    /// This domain, with <paramref name="values"/> drawn as well, one try in 8: edge values of
    /// your own, such as <c>Integers().AtLeast(1).AtMost(3000).Edges(1900, 2000, 2100)</c>.
    /// </summary>
    /// <param name="values">The edges.</param>
    /// <returns>The domain with its edges.</returns>
    /// <example>
    /// <code>
    /// static bool Leap(int year) => year % 4 == 0 &amp;&amp; (year % 100 != 0 || year % 400 == 0);
    /// var years = Integers().AtLeast(1).AtMost(3000).Edges(1900, 2000, 2100);
    /// ForAll(years).Check(year => Assert.Equal(Leap(year), DateTime.IsLeapYear(year)));
    /// </code>
    /// </example>
    public Domain<T> Edges(params T[] values) => new Edges<T>(this, values);

    /// <summary>
    /// This domain, its values written in a failure's <c>pin it</c> line as <paramref name="form"/>
    /// writes them, for a type C# has no literal for: <c>Moneys().WrittenAs(amount =&gt;
    /// $"Money.Parse(\"{amount}\")")</c>. A list, record or map holding one pins too. The
    /// counterexample line shows the value as before, and it draws exactly as this domain does. A
    /// form that throws leaves the value with no source form.
    /// </summary>
    /// <param name="form">The C# that makes a value.</param>
    /// <returns>The domain, written as said.</returns>
    /// <example>
    /// <code>
    /// var versions = Integers().AtLeast(0).AtMost(99).Map(minor => new Version(1, minor))
    ///     .WrittenAs(version => $"new Version(\"{version}\")");
    /// ForAll(versions).Check(version => Assert.Equal(version, Version.Parse(version.ToString())));
    /// </code>
    /// </example>
    public Domain<T> WrittenAs(Func<T, string> form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return new WrittenAs<T>(this, form);
    }

    /// <summary>
    /// This domain, its draw named <paramref name="label"/> wherever a failure names a draw: the
    /// counterexample line, <c>amount = 100</c>, and the pin's block comments. It draws as this
    /// domain does, from the same choices.
    /// </summary>
    /// <param name="label">The draw's name.</param>
    /// <returns>The named domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Integers().AtLeast(0).Named("amount"))
    ///     .Check(amount => Assert.True(amount >= 0));
    /// </code>
    /// </example>
    public Domain<T> Named(string label) => new NamedDomain<T>(this, label);
}

/// <summary>A domain whose values are drawn by a function of the source: made by <c>Domain(source =&gt; …)</c>.</summary>
internal sealed class Made<T>(Func<Source, T> body, string? refusal = null) : Domain<T>
{
    internal override string? Refusal => refusal;

    internal override string Shape => "Domain(…)";

    public override T Draw(Source source) => body(source);
}

/// <summary>A domain's values passed through a function: made by <c>Map</c>.</summary>
internal sealed class Mapped<TFrom, T>(Domain<TFrom> domain, Func<TFrom, T> transform) : Domain<T>
{
    internal override string? Refusal => domain.Refusal;

    internal override string Shape => domain.Shape + ".Map(…)";

    public override T Draw(Source source) => transform(source.Draw(domain));
}

/// <summary>A value from the domain another value picks: made by <c>FlatMap</c>.</summary>
internal sealed class FlatMapped<TFrom, T>(Domain<TFrom> domain, Func<TFrom, Domain<T>> pick) : Domain<T>
{
    internal override string? Refusal => domain.Refusal;

    internal override string Shape => domain.Shape + ".FlatMap(…)";

    public override T Draw(Source source) => source.Draw(pick(source.Draw(domain)));
}

/// <summary>A domain whose draw a failure names: made by <c>Named</c>.</summary>
internal sealed class NamedDomain<T>(Domain<T> domain, string label) : Domain<T>
{
    internal override string? Refusal => domain.Refusal;

    internal override int Cases => domain.Cases;

    internal override string? Name => label;

    internal override string Shape => domain.Shape;

    internal override IReadOnlyList<ulong>? PlainChoices(T value) => domain.PlainChoices(value);

    public override T Draw(Source source) => domain.Draw(source);
}

/// <summary>A domain's values that pass a test: made by <c>Filter</c>.</summary>
internal sealed class Filtered<T>(Domain<T> domain, Func<T, bool> keep, (string By, string Shape) said) : Domain<T>
{
    /// <summary>How many values a filter draws before it discards the try.</summary>
    internal const int Attempts = 100;

    internal override string? Refusal => domain.Refusal;

    internal override int Cases => domain.Cases;

    internal override string? Name => domain.Name;

    internal override string Shape => domain.Shape + said.Shape;

    /// <summary>The first value drawn that the filter keeps; the try rejected after 100 that it doesn't.</summary>
    public override T Draw(Source source)
    {
        var filter = source.Open(Label.Filter);
        try
        {
            var value = source.Draw(domain, Label.Attempt);
            var attempts = 1;
            while (!keep(value) && attempts < Attempts)
            {
                value = source.Draw(domain, Label.Attempt);
                attempts++;
            }
            var kept = keep(value);
            if (!kept)
            {
                source.Reject(said.By);
            }
            Running.DrawClock.Filtered(attempts, kept);
            return value;
        }
        finally
        {
            source.Close(filter);
        }
    }
}

/// <summary>
/// A domain with edge values of your own: made by <c>Edges</c>. It draws as
/// <c>OneOf(Weighted(7, domain), Elements(values))</c> draws, a part, then its value.
/// </summary>
internal sealed class Edges<T>(Domain<T> domain, IReadOnlyList<T> values) : Domain<T>
{
    /// <summary>How often <c>Edges</c> draws one of its values: one try in this many.</summary>
    private const ulong OneIn = 8;

    internal override string? Refusal => domain.Refusal;

    internal override int Cases => domain.Cases;

    internal override string? Name => domain.Name;

    internal override string Shape => $"{domain.Shape}.Edges({values.Count})";

    /// <summary>The domain's part, then its choices for the value.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(T value) =>
        domain.PlainChoices(value) is { } plain ? [0, .. plain] : null;

    /// <summary>
    /// A part, then its value: the domain seven picks in eight, else one of the edges. An edge says
    /// the choices the domain draws it from plainly, and a plain value that is an edge says its
    /// edge's, so a counterexample shrinks to the smallest value that fails, among the edges first.
    /// </summary>
    public override T Draw(Source source)
    {
        var mark = source.Mark;
        const ulong last = OneIn - 1;
        if (source.Even(last) < last)
        {
            var plainValue = source.Draw(domain);
            var at = IndexOf(plainValue);
            if (at >= 0)
            {
                source.AsEdge(mark, source.Checked(this, plainValue, [last, (ulong)at]));
            }
            return plainValue;
        }
        var value = values[(int)source.Even((ulong)(values.Count - 1))];
        source.Plainly(mark, source.Checked(this, value, PlainChoices(value)));
        return value;
    }

    private int IndexOf(T value)
    {
        for (var at = 0; at < values.Count; at++)
        {
            if (EqualityComparer<T>.Default.Equals(values[at], value))
            {
                return at;
            }
        }
        return -1;
    }
}

/// <summary>
/// A domain's values in another form, the domain's own draws and nothing more, so its choices,
/// spans, name and shape are the domain's: an F# <c>list</c> of what <c>Lists</c> draws.
/// <see cref="Inner"/> is the domain, which a refinement of it refines.
/// </summary>
internal sealed class Converted<TFrom, T>(Domain<TFrom> domain, Func<TFrom, T> convert) : Domain<T>
{
    internal Domain<TFrom> Inner => domain;

    internal Func<TFrom, T> Convert => convert;

    internal override string? Refusal => domain.Refusal;

    internal override int Cases => domain.Cases;

    internal override string? Name => domain.Name;

    internal override string Shape => domain.Shape;

    public override T Draw(Source source) => convert(source.Draw(domain));
}
