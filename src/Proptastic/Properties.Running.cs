namespace Proptastic;

public static partial class Properties
{
    /// <summary>A property of one draw from <paramref name="domain"/>: <c>ForAll(Lists(Integers())).Check(xs => …)</c>.</summary>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()))
    ///     .Check(xs => Assert.Equal(xs.Count, xs.Order().Count()));
    /// </code>
    /// </example>
    public static Property<T> ForAll<T>(Domain<T> domain) => new(domain);

    /// <summary>A property of a draw from each of 2 domains, in order.</summary>
    public static Property<T1, T2> ForAll<T1, T2>(Domain<T1> first, Domain<T2> second) => new(first, second);

    /// <summary>A property of a draw from each of 3 domains, in order.</summary>
    public static Property<T1, T2, T3> ForAll<T1, T2, T3>(Domain<T1> first, Domain<T2> second, Domain<T3> third) => new(first, second, third);

    /// <summary>A property of a draw from each of 4 domains, in order.</summary>
    public static Property<T1, T2, T3, T4> ForAll<T1, T2, T3, T4>(Domain<T1> first, Domain<T2> second, Domain<T3> third, Domain<T4> fourth) => new(first, second, third, fourth);

    /// <summary>A property of a draw from each of 5 domains, in order.</summary>
    public static Property<T1, T2, T3, T4, T5> ForAll<T1, T2, T3, T4, T5>(Domain<T1> first, Domain<T2> second, Domain<T3> third, Domain<T4> fourth, Domain<T5> fifth) => new(first, second, third, fourth, fifth);

    /// <summary>A property of a draw from each of 6 domains, in order.</summary>
    public static Property<T1, T2, T3, T4, T5, T6> ForAll<T1, T2, T3, T4, T5, T6>(Domain<T1> first, Domain<T2> second, Domain<T3> third, Domain<T4> fourth, Domain<T5> fifth, Domain<T6> sixth) => new(first, second, third, fourth, fifth, sixth);
}
