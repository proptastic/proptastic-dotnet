using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
    private readonly Domain<T> domain;
    private IReadOnlyList<T> examples = [];
    private Seed? seed;
    private int? tries;
    private string? id;
    private bool exhaustively;
    private ImmutableDictionary<string, string> allowed = ImmutableDictionary<string, string>.Empty;

    internal Property(Domain<T> domain) => this.domain = domain;

    /// <summary>An input to check before any random try, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T> Example(T value) => this with { examples = [.. examples, value] };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T> Seed(ulong value) => this with { seed = new Seed(value) };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T> Tries(int count) => this with { tries = count };

    /// <summary>
    /// The key of the property's corpus, in place of its test's class and name, so renaming or
    /// moving the test keeps its entries: letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, as a
    /// folder's name is. <c>ForAll(Strings()).Id("strings-round-trip").Check(text => …)</c>.
    /// </summary>
    public Property<T> Id(string name) => this with { id = Keys.Checked(name) };

    /// <summary>
    /// Every value the draws can take, once each, in place of random tries, so a pass has checked
    /// them all: <c>ForAll(Integers().AtLeast(1).AtMost(12), Booleans()).Exhaustively()</c>. Draws
    /// with more than 100,000 are refused; the seed draws nothing.
    /// </summary>
    public Property<T> Exhaustively() => this with { exhaustively = true };

    /// <summary>
    /// A health check that's fine for this property, and why: <c>.Allow("filter", "most strings
    /// aren't dates")</c>. The check isn't made. The checks are <c>filter</c>, <c>large</c>,
    /// <c>slow</c> and <c>nondeterministic</c>.
    /// </summary>
    public Property<T> Allow(string check, string why) =>
        this with { allowed = allowed.SetItem(Health.Named(check), why) };

    /// <summary>
    /// Runs the property now: the examples, the counterexample its last run saved, its corpus's
    /// entries, then the random tries. It throws a <see cref="PropertyFailedException"/> on the
    /// first that fails, after shrinking it. The test's name, <paramref name="test"/>, keys the
    /// random stream, so a renamed copy draws the same; the file it's called in,
    /// <paramref name="file"/>, finds the project whose folder holds the corpus, and it and
    /// <paramref name="line"/> say where the property is in the manifest. The compiler gives all three.
    /// </summary>
    public void Check(Action<T> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(Asked(check, values => check((T)values[0]!), (test, file, line))).Check();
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
        var asked = Asked(check, values => check((T)values[0]!).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }

    private Asked Asked(Delegate check, Action<object?[]> body, (string Test, string File, int Line) at) =>
        new(
            at.Test,
            source => [source.Draw(domain, Label.Draw)],
            body,
            Names.Of(check, domain.Name),
            [.. examples.Select(example => new object?[] { example })],
            seed,
            tries,
            check.Method.DeclaringType?.Assembly ?? throw new ArgumentException("a check needs a method", nameof(check)),
            Identity.Of(at.Test),
            (at.File, at.Line),
            domain.Shape,
            id)
        { Exhaustively = exhaustively, Allowed = allowed };
}

/// <summary>A property of two draws: <c>ForAll(Integers(), Strings()).Check((number, text) => …)</c>.</summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed partial record Property<T1, T2>
{
    private readonly Domain<T1> first;
    private readonly Domain<T2> second;
    private IReadOnlyList<(T1, T2)> examples = [];
    private Seed? seed;
    private int? tries;
    private string? id;
    private bool exhaustively;
    private ImmutableDictionary<string, string> allowed = ImmutableDictionary<string, string>.Empty;

    internal Property(Domain<T1> first, Domain<T2> second) => (this.first, this.second) = (first, second);

    /// <summary>An input to check before any random try, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T1, T2> Example(T1 one, T2 two) => this with { examples = [.. examples, (one, two)] };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T1, T2> Seed(ulong value) => this with { seed = new Seed(value) };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T1, T2> Tries(int count) => this with { tries = count };

    /// <summary>
    /// The key of the property's corpus, in place of its test's class and name, so renaming or
    /// moving the test keeps its entries: letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, as a
    /// folder's name is. <c>ForAll(Strings()).Id("strings-round-trip").Check(text => …)</c>.
    /// </summary>
    public Property<T1, T2> Id(string name) => this with { id = Keys.Checked(name) };

    /// <summary>
    /// Every value the draws can take, once each, in place of random tries, so a pass has checked
    /// them all: <c>ForAll(Integers().AtLeast(1).AtMost(12), Booleans()).Exhaustively()</c>. Draws
    /// with more than 100,000 are refused; the seed draws nothing.
    /// </summary>
    public Property<T1, T2> Exhaustively() => this with { exhaustively = true };

    /// <summary>
    /// A health check that's fine for this property, and why: <c>.Allow("filter", "most strings
    /// aren't dates")</c>. The check isn't made. The checks are <c>filter</c>, <c>large</c>,
    /// <c>slow</c> and <c>nondeterministic</c>.
    /// </summary>
    public Property<T1, T2> Allow(string check, string why) =>
        this with { allowed = allowed.SetItem(Health.Named(check), why) };

    /// <summary>Runs the property now, as <see cref="Property{T}.Check(Action{T}, string, string, int)"/> does.</summary>
    public void Check(Action<T1, T2> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(Asked(check, values => check((T1)values[0]!, (T2)values[1]!), (test, file, line))).Check();
    }

    /// <summary>Runs the property now with a check that awaits, as <see cref="Property{T}.CheckAsync(Func{T, Task}, string, string, int)"/> does.</summary>
    public Task CheckAsync(Func<T1, T2, Task> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        var asked = Asked(check, values => check((T1)values[0]!, (T2)values[1]!).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }

    private Asked Asked(Delegate check, Action<object?[]> body, (string Test, string File, int Line) at) =>
        new(
            at.Test,
            source => [source.Draw(first, Label.Draw), source.Draw(second, Label.Draw)],
            body,
            Names.Of(check, first.Name, second.Name),
            [.. examples.Select(example => new object?[] { example.Item1, example.Item2 })],
            seed,
            tries,
            check.Method.DeclaringType?.Assembly ?? throw new ArgumentException("a check needs a method", nameof(check)),
            Identity.Of(at.Test),
            (at.File, at.Line),
            first.Shape + "," + second.Shape,
            id)
        { Exhaustively = exhaustively, Allowed = allowed };
}

/// <summary>What a property's <c>Id</c> takes.</summary>
internal static class Keys
{
    /// <summary><paramref name="name"/>, where it's letters, digits, <c>.</c>, <c>_</c> and <c>-</c>; refused where it isn't.</summary>
    internal static string Checked(string name) =>
        name is { Length: > 0 } && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-')
            ? name
            : throw new ArgumentException($"an id is letters, digits, '.', '_' and '-', as a folder's name is: {name}", nameof(name));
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
