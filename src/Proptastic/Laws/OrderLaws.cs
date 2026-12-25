using System;
using System.Collections.Generic;

namespace Proptastic;

/// <summary>
/// A comparer's laws over three values (decision 150): <c>reflexive</c>, <c>antisymmetric</c> and
/// <c>transitive</c> fail the property; <c>consistent with equals</c> only warns, once a run, as
/// <c>IComparer&lt;T&gt;</c> only recommends it and <c>decimal</c>'s scale breaks it.
/// </summary>
internal sealed class OrderLaws<T>(IComparer<T> comparer)
{
    /// <summary>Whether this run has warned of an order inconsistent with equals: it warns once.</summary>
    private bool warned;

    /// <summary>The first warning of the run, where there's one: what the run says on stderr once it's checked.</summary>
    internal string? Warning { get; private set; }

    /// <summary>The laws over a try's three values, <c>a</c>, <c>b</c> and <c>c</c>.</summary>
    internal void Check(T a, T b, T c)
    {
        if (comparer.Compare(a, a) is var itself and not 0)
        {
            throw new BrokenLaw("reflexive", $"Compare(a, a) is {itself}, not 0");
        }
        T[] values = [a, b, c];
        Antisymmetric(values);
        Transitive(values);
        Consistent(values);
    }

    /// <summary>Each pair compared both ways gives opposite signs, or 0 both ways.</summary>
    private void Antisymmetric(T[] values)
    {
        foreach (var (one, other) in BrokenLaw.Pairs)
        {
            var (there, back) = (comparer.Compare(values[one], values[other]), comparer.Compare(values[other], values[one]));
            if (Math.Sign(there) != -Math.Sign(back))
            {
                var (first, second) = (BrokenLaw.Names[one], BrokenLaw.Names[other]);
                throw new BrokenLaw("antisymmetric", $"Compare({first}, {second}) is {there} and Compare({second}, {first}) is {back}");
            }
        }
    }

    /// <summary><c>a</c> before <c>b</c> and <c>b</c> before <c>c</c> puts <c>a</c> before <c>c</c>, either way round; <c>a</c> level with <c>b</c> puts them the same way from <c>c</c>.</summary>
    private void Transitive(T[] values)
    {
        var ab = Math.Sign(comparer.Compare(values[0], values[1]));
        var bc = Math.Sign(comparer.Compare(values[1], values[2]));
        var ac = Math.Sign(comparer.Compare(values[0], values[2]));
        if (ab != 0 && ab == bc && ac != ab)
        {
            throw new BrokenLaw("transitive", $"Compare(a, b) is {Word(ab)} and Compare(b, c) is {Word(bc)}, but Compare(a, c) is {Word(ac)}");
        }
        if (ab == 0 && ac != bc)
        {
            throw new BrokenLaw("transitive", $"Compare(a, b) is 0, but Compare(a, c) is {Word(ac)} and Compare(b, c) is {Word(bc)}");
        }
    }

    private static string Word(int sign) => sign < 0 ? "negative" : sign > 0 ? "positive" : "0";

    /// <summary>Keeps, once a run, a warning of a pair that compares as 0 exactly when it isn't equal, or the reverse.</summary>
    private void Consistent(T[] values)
    {
        foreach (var (one, other) in BrokenLaw.Pairs)
        {
            var level = comparer.Compare(values[one], values[other]) == 0;
            var equal = EqualityComparer<T>.Default.Equals(values[one], values[other]);
            if (level == equal || warned)
            {
                continue;
            }
            warned = true;
            var (first, second) = (BrokenLaw.Names[one], BrokenLaw.Names[other]);
            Warning = $"! consistent with equals: Compare({first}, {second}) is {(level ? "0" : "not 0")}, but {first}.Equals({second}) is "
                + $"{(equal ? "true" : "false")}, with {first} = {Report.Shown.Of(values[one]).Flat} and {second} = {Report.Shown.Of(values[other]).Flat}: "
                + $"a SortedSet or SortedDictionary ordered so {(level ? "keeps only one of them" : "keeps both as different")}";
        }
    }
}
