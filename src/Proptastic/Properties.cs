using System;
using System.Numerics;

namespace Proptastic;

/// <summary>
/// The vocabulary: where a property starts, <c>ForAll(…)</c>, and the domains it draws from.
/// A test brings it in with <c>using static Proptastic.Properties;</c>, as Java's
/// <c>import static io.proptastic.Proptastic.*</c> does.
/// </summary>
public static partial class Properties
{
    /// <summary>
    /// Every <c>int</c>; bound it with <c>AtLeast</c>, <c>AtMost</c>, <c>GreaterThan</c> and
    /// <c>LessThan</c>. A failure shrinks toward 0, or the bound nearest it.
    /// </summary>
    /// <returns>The integers.</returns>
    public static Integers<int> Integers() => new("Integers()");

    /// <summary>Every value of the integer type <typeparamref name="T"/>: <c>Integers&lt;long&gt;()</c>.</summary>
    /// <typeparam name="T">Any of .NET's fixed-width integers.</typeparam>
    /// <returns>The integers.</returns>
    public static Integers<T> Integers<T>()
        where T : IBinaryInteger<T>, IMinMaxValue<T> => new($"Integers<{typeof(T).Name}>()");

    /// <summary>
    /// Every <c>double</c>, NaN and the infinities among them; <c>Finite()</c> leaves those out,
    /// and so does any bound. A failure shrinks to the plainest number that still fails, <c>0.0</c>
    /// if it can.
    /// </summary>
    /// <returns>The doubles.</returns>
    public static Doubles<double> Doubles() => new("Doubles()");

    /// <summary>Every <c>float</c>, by the laws <c>Doubles()</c> draws by, in a float's own range.</summary>
    /// <returns>The floats.</returns>
    public static Doubles<float> Floats() => new("Floats()");

    /// <summary><c>false</c> and <c>true</c>, each as likely, <c>false</c> the simpler.</summary>
    /// <returns>The booleans.</returns>
    public static Domain<bool> Booleans() => new Booleans();

    /// <summary>Strings of any Unicode scalars, shortest first, leaning to the characters where bugs live.</summary>
    /// <returns>The strings.</returns>
    public static Strings Strings() => new(new Strings.Spec(new Sizing { Words = SizeWords.Lengths }), null);

    /// <summary>Lists of values drawn from <paramref name="elements"/>, shortest first.</summary>
    /// <typeparam name="T">What each element is.</typeparam>
    /// <param name="elements">The domain of each element.</param>
    /// <returns>The lists.</returns>
    public static Lists<T> Lists<T>(Domain<T> elements) => new(elements, new Sizing());

    /// <summary>Sets of distinct values drawn from <paramref name="elements"/>, smallest first.</summary>
    /// <typeparam name="T">What each element is.</typeparam>
    /// <param name="elements">The domain of each element.</param>
    /// <returns>The sets.</returns>
    public static Sets<T> Sets<T>(Domain<T> elements) => new(elements, new Sizing());

    /// <summary>Maps of distinct keys from <paramref name="keys"/>, each to a value from <paramref name="values"/>, smallest first.</summary>
    /// <typeparam name="TKey">What each key is.</typeparam>
    /// <typeparam name="TValue">What each value is.</typeparam>
    /// <param name="keys">The domain of each key.</param>
    /// <param name="values">The domain of each value.</param>
    /// <returns>The maps.</returns>
    public static Maps<TKey, TValue> Maps<TKey, TValue>(Domain<TKey> keys, Domain<TValue> values)
        where TKey : notnull => new(keys, values, new Sizing());

    /// <summary>One of <paramref name="values"/>, each as likely, the first the simplest.</summary>
    /// <typeparam name="T">What each value is.</typeparam>
    /// <param name="values">The values.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Elements<T>(params T[] values) => new Elements<T>(values);

    /// <summary>A value from one of <paramref name="domains"/>, each as likely unless weighted, the first the simplest.</summary>
    /// <typeparam name="T">What each domain draws.</typeparam>
    /// <param name="domains">The domains.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> OneOf<T>(params Domain<T>[] domains) => new OneOf<T>(domains);

    /// <summary><paramref name="domain"/>, weighing <paramref name="weight"/> in a <c>OneOf</c>.</summary>
    /// <typeparam name="T">What the domain draws.</typeparam>
    /// <param name="weight">Its weight, 1 or more.</param>
    /// <param name="domain">The domain.</param>
    /// <returns>The weighted domain.</returns>
    public static Domain<T> Weighted<T>(int weight, Domain<T> domain) => new Weighted<T>(weight, domain);

    /// <summary>Your own domain: each value drawn from the <see cref="Source"/> the function is handed, in the order written.</summary>
    /// <typeparam name="T">What it draws.</typeparam>
    /// <param name="body">How to draw a value.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Domain<T>(Func<Source, T> body) => new Made<T>(body);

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
