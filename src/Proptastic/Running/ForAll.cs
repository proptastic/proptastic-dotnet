namespace Proptastic;

public static partial class Proptastic
{
    /// <summary>A property of one draw from <paramref name="domain"/>: <c>ForAll(Lists(Integers())).Check(xs => …)</c>.</summary>
    public static Property<T> ForAll<T>(Domain<T> domain) => new(domain);

    /// <summary>A property of a draw from each domain, in order.</summary>
    public static Property<T1, T2> ForAll<T1, T2>(Domain<T1> first, Domain<T2> second) => new(first, second);
}
