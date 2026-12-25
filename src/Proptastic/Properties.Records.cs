using System;

namespace Proptastic;

// Booleans, picks among values and domains, and domains of your own: records and combinators.
public static partial class Properties
{
    /// <summary><c>false</c> and <c>true</c>, each as likely, <c>false</c> the simpler.</summary>
    /// <returns>The booleans.</returns>
    /// <example>
    /// <code>
    /// ForAll(Booleans(), Booleans())
    ///     .Check((a, b) => Assert.Equal(!(a &amp;&amp; b), !a || !b));
    /// </code>
    /// </example>
    public static Domain<bool> Booleans() => new Booleans();

    /// <summary>One of <paramref name="values"/>, each as likely, the first the simplest.</summary>
    /// <typeparam name="T">What each value is.</typeparam>
    /// <param name="values">The values.</param>
    /// <returns>The domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Elements("buy", "sell", "hold"))
    ///     .Check(side => Assert.Contains(side, new[] { "buy", "sell", "hold" }));
    /// </code>
    /// </example>
    public static Domain<T> Elements<T>(params T[] values) => new Elements<T>(values);

    /// <summary>A value from one of <paramref name="domains"/>, each as likely unless weighted, the first the simplest.</summary>
    /// <typeparam name="T">What each domain draws.</typeparam>
    /// <param name="domains">The domains.</param>
    /// <returns>The domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(OneOf(Integers().AtMost(-1), Integers().AtLeast(1)))
    ///     .Check(n => Assert.Equal(1, n / n));
    /// </code>
    /// </example>
    public static Domain<T> OneOf<T>(params Domain<T>[] domains) => new OneOf<T>(domains);

    /// <summary><paramref name="domain"/>, weighing <paramref name="weight"/> in a <c>OneOf</c>.</summary>
    /// <typeparam name="T">What the domain draws.</typeparam>
    /// <param name="weight">Its weight, 1 or more.</param>
    /// <param name="domain">The domain.</param>
    /// <returns>The weighted domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(OneOf(Weighted(9, Integers().AtLeast(0)), Weighted(1, Integers().AtMost(-1))))
    ///     .Check(n => Assert.Equal(n &lt; 0, Math.Sign(n) == -1));
    /// </code>
    /// </example>
    public static Domain<T> Weighted<T>(int weight, Domain<T> domain) => new Weighted<T>(weight, domain);

    /// <summary>Your own domain: each value drawn from the <see cref="Source"/> the function is handed, in the order written.</summary>
    /// <typeparam name="T">What it draws.</typeparam>
    /// <param name="body">How to draw a value.</param>
    /// <returns>The domain.</returns>
    /// <example>
    /// <code>
    /// var points = Domain(source => (X: source.Draw(Integers()), Y: source.Draw(Integers())));
    /// ForAll(points).Check(point => Assert.Equal(point, (point.X, point.Y)));
    /// </code>
    /// </example>
    public static Domain<T> Domain<T>(Func<Source, T> body) => new Made<T>(body);

    /// <summary>A value made from one drawn from the domain, in a field's span, as a record of one field.</summary>
    /// <typeparam name="TA">The first field.</typeparam>
    /// <typeparam name="T">What it makes.</typeparam>
    /// <param name="first">The first field's domain.</param>
    /// <param name="make">What to make of the fields.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Domain<TA, T>(Domain<TA> first, Func<TA, T> make) =>
        Record(
            source => make(source.Draw(first, Label.Field)),
            first.Refusal);

    /// <summary>A value made from one drawn from each domain, in order, each in a field's span.</summary>
    /// <typeparam name="TA">The first field.</typeparam>
    /// <typeparam name="TB">The second field.</typeparam>
    /// <typeparam name="T">What it makes.</typeparam>
    /// <param name="first">The first field's domain.</param>
    /// <param name="second">The second field's domain.</param>
    /// <param name="make">What to make of the fields.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Domain<TA, TB, T>(Domain<TA> first, Domain<TB> second, Func<TA, TB, T> make) =>
        Record(source => make(source.Draw(first, Label.Field), source.Draw(second, Label.Field)), first.Refusal ?? second.Refusal);

    /// <summary>A value made from one drawn from each domain, in order, each in a field's span.</summary>
    /// <typeparam name="TA">The first field.</typeparam>
    /// <typeparam name="TB">The second field.</typeparam>
    /// <typeparam name="TC">The third field.</typeparam>
    /// <typeparam name="T">What it makes.</typeparam>
    /// <param name="first">The first field's domain.</param>
    /// <param name="second">The second field's domain.</param>
    /// <param name="third">The third field's domain.</param>
    /// <param name="make">What to make of the fields.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Domain<TA, TB, TC, T>(Domain<TA> first, Domain<TB> second, Domain<TC> third, Func<TA, TB, TC, T> make) =>
        Record(
            source => make(source.Draw(first, Label.Field), source.Draw(second, Label.Field), source.Draw(third, Label.Field)),
            first.Refusal ?? second.Refusal ?? third.Refusal);

    /// <summary>A value made from one drawn from each domain, in order, each in a field's span.</summary>
    /// <typeparam name="TA">The first field.</typeparam>
    /// <typeparam name="TB">The second field.</typeparam>
    /// <typeparam name="TC">The third field.</typeparam>
    /// <typeparam name="TD">The fourth field.</typeparam>
    /// <typeparam name="T">What it makes.</typeparam>
    /// <param name="first">The first field's domain.</param>
    /// <param name="second">The second field's domain.</param>
    /// <param name="third">The third field's domain.</param>
    /// <param name="fourth">The fourth field's domain.</param>
    /// <param name="make">What to make of the fields.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Domain<TA, TB, TC, TD, T>(Domain<TA> first, Domain<TB> second, Domain<TC> third, Domain<TD> fourth, Func<TA, TB, TC, TD, T> make) =>
        Record(
            source => make(source.Draw(first, Label.Field), source.Draw(second, Label.Field), source.Draw(third, Label.Field), source.Draw(fourth, Label.Field)),
            first.Refusal ?? second.Refusal ?? third.Refusal ?? fourth.Refusal);

    /// <summary>A value made from one drawn from each domain, in order, each in a field's span.</summary>
    /// <typeparam name="TA">The first field.</typeparam>
    /// <typeparam name="TB">The second field.</typeparam>
    /// <typeparam name="TC">The third field.</typeparam>
    /// <typeparam name="TD">The fourth field.</typeparam>
    /// <typeparam name="TE">The fifth field.</typeparam>
    /// <typeparam name="T">What it makes.</typeparam>
    /// <param name="first">The first field's domain.</param>
    /// <param name="second">The second field's domain.</param>
    /// <param name="third">The third field's domain.</param>
    /// <param name="fourth">The fourth field's domain.</param>
    /// <param name="fifth">The fifth field's domain.</param>
    /// <param name="make">What to make of the fields.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Domain<TA, TB, TC, TD, TE, T>(Domain<TA> first, Domain<TB> second, Domain<TC> third, Domain<TD> fourth, Domain<TE> fifth, Func<TA, TB, TC, TD, TE, T> make) =>
        Record(
            source => make(source.Draw(first, Label.Field), source.Draw(second, Label.Field), source.Draw(third, Label.Field), source.Draw(fourth, Label.Field), source.Draw(fifth, Label.Field)),
            first.Refusal ?? second.Refusal ?? third.Refusal ?? fourth.Refusal ?? fifth.Refusal);

    /// <summary>A value made from one drawn from each domain, in order, each in a field's span.</summary>
    /// <typeparam name="TA">The first field.</typeparam>
    /// <typeparam name="TB">The second field.</typeparam>
    /// <typeparam name="TC">The third field.</typeparam>
    /// <typeparam name="TD">The fourth field.</typeparam>
    /// <typeparam name="TE">The fifth field.</typeparam>
    /// <typeparam name="TF">The sixth field.</typeparam>
    /// <typeparam name="T">What it makes.</typeparam>
    /// <param name="first">The first field's domain.</param>
    /// <param name="second">The second field's domain.</param>
    /// <param name="third">The third field's domain.</param>
    /// <param name="fourth">The fourth field's domain.</param>
    /// <param name="fifth">The fifth field's domain.</param>
    /// <param name="sixth">The sixth field's domain.</param>
    /// <param name="make">What to make of the fields.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Domain<TA, TB, TC, TD, TE, TF, T>(Domain<TA> first, Domain<TB> second, Domain<TC> third, Domain<TD> fourth, Domain<TE> fifth, Domain<TF> sixth, Func<TA, TB, TC, TD, TE, TF, T> make) =>
        Record(
            source => make(source.Draw(first, Label.Field), source.Draw(second, Label.Field), source.Draw(third, Label.Field), source.Draw(fourth, Label.Field), source.Draw(fifth, Label.Field), source.Draw(sixth, Label.Field)),
            first.Refusal ?? second.Refusal ?? third.Refusal ?? fourth.Refusal ?? fifth.Refusal ?? sixth.Refusal);

    /// <summary>A record: what <paramref name="fields"/> draws, in a record's span.</summary>
    private static Made<T> Record<T>(Func<Source, T> fields, string? refusal) =>
        new(source =>
        {
            var record = source.Open(Label.Record);
            var value = fields(source);
            source.Close(record);
            return value;
        }, refusal);
}
