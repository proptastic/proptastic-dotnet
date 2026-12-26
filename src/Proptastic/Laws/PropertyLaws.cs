using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Proptastic.Running;

namespace Proptastic;

// A one-draw property's laws, checks that end its chain (decisions 150, 151, 171 and 172).
public sealed partial record Property<T>
{
    /// <summary>Why a three-value example is refused by a check of one value.</summary>
    private const string ThreeForLaws =
        "proptastic: an example of three values, .Example(a, b, c), is for CheckEquals() and CheckOrdering(…)";

    private IReadOnlyList<(T A, T B, T C)> trios = [];

    /// <summary>
    /// Three values to check the laws on before any random try: <c>a</c>, <c>b</c> and <c>c</c>,
    /// as a law's failure pins them. Only <c>CheckEquals()</c> and <c>CheckOrdering(…)</c> take them.
    /// </summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <param name="c">The third value.</param>
    /// <returns>The property with the example.</returns>
    public Property<T> Example(T a, T b, T c) => this with { trios = [.. trios, (a, b, c)] };

    /// <summary>
    /// Runs the property now as equality's laws over three values the domain draws, <c>a</c>,
    /// <c>b</c> and <c>c</c>, by <c>EqualityComparer&lt;T&gt;.Default</c>, as a <c>HashSet</c>
    /// compares: <c>ForAll(versions).CheckEquals()</c>. <c>b</c> is drawn again from <c>a</c>'s
    /// choices one try in 4, and near it one in 4, and <c>c</c> from <c>b</c> the same way, so
    /// equal and nearly equal values meet. <c>reflexive</c>, <c>symmetric</c>, <c>transitive</c>,
    /// <c>hash</c>, equal values have equal hash codes, and <c>null</c>, <c>a.Equals(null)</c> is
    /// false and doesn't throw: each fails the property, named in the failure. A failure shrinks the
    /// three together, and is pinned as <c>.Example(a, b, c)</c>.
    /// </summary>
    /// <param name="test">The test's name, which keys the random stream; the compiler gives it.</param>
    /// <param name="file">The file the property is in; the compiler gives it.</param>
    /// <param name="line">The line the property is on; the compiler gives it.</param>
    /// <example>
    /// <code>
    /// public record Point(int X, int Y);
    ///
    /// ForAll(Domain(Integers(), Integers(), (x, y) => new Point(x, y)))
    ///     .CheckEquals();
    /// </code>
    /// </example>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void CheckEquals([CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Laws("CheckEquals()", EqualityLaws.Check, Assembly.GetCallingAssembly(), (test, file, line));

    /// <summary>
    /// Runs the property now as <paramref name="comparer"/>'s laws over three values the domain
    /// draws, as <c>CheckEquals()</c> draws them: <c>ForAll(versions).CheckOrdering(byNumber)</c>.
    /// <c>reflexive</c>, comparing <c>a</c> with itself gives 0; <c>antisymmetric</c>, two values
    /// compared both ways give opposite signs or 0 both ways; and <c>transitive</c>, an order of
    /// <c>a</c>, <c>b</c> and <c>c</c> that holds pairwise holds from <c>a</c> to <c>c</c>, fail
    /// the property, each named in the failure. <c>consistent with equals</c>, comparing gives 0
    /// exactly when the two are equal, only warns, on stderr: a <c>SortedSet</c> ordered so keeps
    /// only one of two values it calls level. A failure shrinks the three together, and is pinned as
    /// <c>.Example(a, b, c)</c>.
    /// </summary>
    /// <param name="comparer">The order to check.</param>
    /// <param name="test">The test's name, which keys the random stream; the compiler gives it.</param>
    /// <param name="file">The file the property is in; the compiler gives it.</param>
    /// <param name="line">The line the property is on; the compiler gives it.</param>
    /// <example>
    /// <code>
    /// ForAll(Strings())
    ///     .CheckOrdering(StringComparer.Ordinal);
    /// </code>
    /// </example>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void CheckOrdering(IComparer<T> comparer, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        Ordered("CheckOrdering(…)", comparer, Assembly.GetCallingAssembly(), (test, file, line));
    }

    /// <summary>
    /// Runs the property now as the values' own order's laws, <c>Comparer&lt;T&gt;.Default</c>'s,
    /// as <see cref="CheckOrdering(IComparer{T}, string, string, int)"/> checks a comparer's.
    /// </summary>
    /// <param name="test">The test's name, which keys the random stream; the compiler gives it.</param>
    /// <param name="file">The file the property is in; the compiler gives it.</param>
    /// <param name="line">The line the property is on; the compiler gives it.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void CheckOrdering([CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Ordered("CheckOrdering()", Comparer<T>.Default, Assembly.GetCallingAssembly(), (test, file, line));

    /// <summary>Refuses a three-value example before <paramref name="called"/>, a check of one value.</summary>
    private void OneValue(string called)
    {
        if (trios.Count > 0)
        {
            throw new InvalidOperationException(Report.Dialect.Hinted($"{ThreeForLaws}: {called} draws one, pinned as .Example(a)"));
        }
    }

    /// <summary><paramref name="comparer"/>'s laws, run as <paramref name="called"/>, then its warning, once.</summary>
    internal void Ordered(string called, IComparer<T> comparer, Assembly tests, (string Test, string File, int Line) at)
    {
        var laws = new OrderLaws<T>(comparer);
        try
        {
            Laws(called, laws.Check, tests, at);
        }
        finally
        {
            if (laws.Warning is { } warning)
            {
                Console.Error.WriteLine(warning);
            }
        }
    }

    /// <summary>The laws <paramref name="check"/> over three draws from the domain, <c>a</c>, <c>b</c> and <c>c</c>, run as <paramref name="called"/>.</summary>
    internal void Laws(string called, Action<T, T, T> check, Assembly tests, (string Test, string File, int Line) at)
    {
        if (chain.Examples.Count > 0)
        {
            throw new InvalidOperationException(Report.Dialect.Hinted($"proptastic: {called} draws three values, a, b and c: pin them as .Example(a, b, c)"));
        }
        var first = new Again<T>(domain, null);
        var second = new Again<T>(domain, first);
        var third = new Again<T>(domain, second);
        var asked = new Asked(
            at.Test,
            source => [source.Draw(first, Label.Draw), source.Draw(second, Label.Draw), source.Draw(third, Label.Draw)],
            values => check(values.At<T>(0), values.At<T>(1), values.At<T>(2)),
            BrokenLaw.Names,
            [.. trios.Select(trio => new Example([trio.A, trio.B, trio.C]))],
            chain.Seed,
            chain.Tries,
            tests,
            Identity.Of(at.Test),
            (at.File, at.Line),
            domain.Shape);
        new Run(asked).Check();
    }
}
