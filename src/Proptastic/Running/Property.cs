using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Proptastic.Running;

namespace Proptastic;

/// <summary>
/// A property of one draw: <c>ForAll(Lists(Integers())).Check(xs => …)</c>. Each method returns a
/// new property, so one can be built up and checked more than once.
/// </summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed partial record Property<T>
{
    /// <summary>The domain itself, which a law draws three times (decision 172).</summary>
    private readonly Domain<T> domain;

    private Chain chain;

    /// <summary>What the property says before its check, as another language's entry points run it.</summary>
    internal Chain Chained => chain;

    internal Property(Domain<T> domain)
    {
        this.domain = domain;
        chain = Chain.Of(Drawing.Of(domain));
    }

    /// <summary>An input to check before any random try, as a failure's <c>pin it</c> line writes it.</summary>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()))
    ///     .Example([0, 0]) // the input a failure's pin it line gave
    ///     .Check(xs => Assert.Equal(xs.Count, xs.Order().Count()));
    /// </code>
    /// </example>
    public Property<T> Example(T value) => this with { chain = chain.Example(value) };

    /// <summary>
    /// Inputs to check before any random try, in order, each as <see cref="Example(T)"/> checks
    /// it: <c>.Examples([0, -1, int.MaxValue])</c>, or the rows a test framework's own data feeds.
    /// </summary>
    /// <example>
    /// <code>
    /// ForAll(Integers())
    ///     .Examples([0, -1, int.MaxValue, int.MinValue])
    ///     .Check(n => Assert.Equal(n, int.Parse(n.ToString(), CultureInfo.CurrentCulture)));
    /// </code>
    /// </example>
    public Property<T> Examples(IEnumerable<T> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return this with { chain = values.Aggregate(chain, (said, value) => said.Example(value)) };
    }

    /// <summary>
    /// Where the example before came from, <c>.Example("a\tb").Via("issue 123")</c>: a failure on
    /// it says so. The <c>mutastic:</c> prefix is kept for the counterexamples mutastic proposes.
    /// </summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    /// <example>
    /// <code>
    /// ForAll(Strings())
    ///     .Example("a\tb").Via("issue 123")
    ///     .Check(text => Assert.Equal(text, string.Join('\t', text.Split('\t'))));
    /// </code>
    /// </example>
    public Property<T> Via(string text) => this with { chain = chain.Via(text) };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()))
    ///     .Seed(0x5eed)
    ///     .Check(xs => Assert.Equal(xs, xs.AsEnumerable().Reverse().Reverse()));
    /// </code>
    /// </example>
    public Property<T> Seed(ulong value) => this with { chain = chain with { Seed = new Seed(value) } };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    /// <example>
    /// <code>
    /// ForAll(Sets(Integers()))
    ///     .Tries(500)
    ///     .Check(set => Assert.Equal(set.Count, set.Distinct().Count()));
    /// </code>
    /// </example>
    public Property<T> Tries(int count) => this with { chain = chain with { Tries = count } };

    /// <summary>
    /// The key of the property's corpus, in place of its test's class and name, so renaming or
    /// moving the test keeps its entries: letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, as a
    /// folder's name is. <c>ForAll(Strings()).Id("strings-round-trip").Check(text => …)</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// static string RoundTrip(string text) =>
    ///     Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text));
    /// ForAll(Strings())
    ///     .Id("strings-round-trip")
    ///     .Check(text => Assert.Equal(text, RoundTrip(text)));
    /// </code>
    /// </example>
    public Property<T> Id(string name) => this with { chain = chain.Keyed(name) };

    /// <summary>
    /// Every value the draws can take, once each, in place of random tries, so a pass has checked
    /// them all: <c>ForAll(Integers().AtLeast(1).AtMost(12), Booleans()).Exhaustively()</c>. Draws
    /// with more than 100,000 are refused; the seed draws nothing.
    /// </summary>
    /// <example>
    /// <code>
    /// ForAll(Integers().AtLeast(1).AtMost(12), Booleans())
    ///     .Exhaustively()
    ///     .Check((month, leap) =>
    ///         Assert.InRange(DateTime.DaysInMonth(leap ? 2024 : 2023, month), 28, 31));
    /// </code>
    /// </example>
    public Property<T> Exhaustively() => this with { chain = chain with { Exhaustively = true } };

    /// <summary>
    /// A health check that's fine for this property, and why: <c>.Allow("filter", "most strings
    /// aren't dates")</c>. The check isn't made. The checks are <c>filter</c>, <c>large</c>,
    /// <c>slow</c> and <c>nondeterministic</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// ForAll(Integers().Filter(n => n % 5 == 0))
    ///     .Allow("filter", "the check is of multiples of five, one number in five")
    ///     .Check(n => Assert.Equal(0, n % 5));
    /// </code>
    /// </example>
    public Property<T> Allow(string check, string why) => this with { chain = chain.Allowing(check, why) };

    /// <summary>
    /// Runs the property now: the examples, the counterexample its last run saved, its corpus's
    /// entries, then the random tries. It throws a <see cref="PropertyFailedException"/> on the
    /// first that fails, after shrinking it. The test's name, <paramref name="test"/>, keys the
    /// random stream, so a renamed copy draws the same; the file it's called in,
    /// <paramref name="file"/>, finds the project whose folder holds the corpus, and it and
    /// <paramref name="line"/> say where the property is in the manifest. The compiler gives all three.
    /// </summary>
    /// <example>
    /// <code>
    /// ForAll(Strings())
    ///     .Check(text => Assert.Equal(text.Length, (text + text).Length / 2));
    /// </code>
    /// </example>
    public void Check(Action<T> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        OneValue(".Check(…)");
        new Run(chain.Asked(check, values => check(values.At<T>(0)), (test, file, line))).Check();
    }

    /// <summary>
    /// Runs the property now, as <see cref="Check(Action{T}, string, string, int)"/> does, with a check that
    /// awaits: <c>await ForAll(…).CheckAsync(async xs => …)</c>. Each try's check runs to its end
    /// before the next starts, off the test's own context, so a check that blocks can't stall it.
    /// It has a name of its own, not an overload of <c>Check</c>, as a lambda that only throws
    /// would bind to it, and its Task, unawaited, would drop the failure.
    /// </summary>
    public Task CheckAsync(Func<T, Task> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        OneValue(".CheckAsync(…)");
        var asked = chain.Asked(check, values => check(values.At<T>(0)).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }
}

/// <summary>
/// The names a check's parameters give its draws, <c>xs</c> in <c>xs => …</c>, else the names
/// their domains were given with <c>Named</c>. A discard, <c>_</c>, names nothing.
/// </summary>
internal static class Names
{
    internal static IReadOnlyList<string?> Of(Delegate check, params string?[] named) =>
        [.. check.Method.GetParameters().Select((parameter, place) => Read(parameter.Name) ?? named.ElementAtOrDefault(place))];

    private static string? Read(string? name) => name is { Length: > 0 } and not "_" && !name.StartsWith('<') ? name : null;
}
