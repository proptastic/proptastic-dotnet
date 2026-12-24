using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Proptastic.Running;

namespace Proptastic;

/// <summary>
/// A property of one draw: <c>ForAll(Lists(Integers())).Check(xs => …)</c>. Each method returns a
/// new property, so one can be built up and checked more than once.
/// </summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed record Property<T>
{
    private readonly Domain<T> domain;
    private IReadOnlyList<T> examples = [];
    private Seed? seed;
    private int? tries;

    internal Property(Domain<T> domain) => this.domain = domain;

    /// <summary>An input to check before any random try, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T> Example(T value) => this with { examples = [.. examples, value] };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T> Seed(ulong value) => this with { seed = new Seed(value) };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T> Tries(int count) => this with { tries = count };

    /// <summary>
    /// Runs the property now: the examples, then the random tries. It throws a
    /// <see cref="PropertyFailedException"/> on the first that fails, after shrinking it. The
    /// test's name, <paramref name="test"/>, keys the random stream, so a renamed copy draws the same.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Check(Action<T> check, [CallerMemberName] string test = "")
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(new Asked(
            test,
            source => [source.Draw(domain, Label.Draw)],
            values => check((T)values[0]!),
            Names.Of(check),
            [.. examples.Select(example => new object?[] { example })],
            seed,
            tries,
            check.Method.DeclaringType?.Assembly ?? Assembly.GetCallingAssembly())).Check();
    }
}

/// <summary>A property of two draws: <c>ForAll(Integers(), Strings()).Check((number, text) => …)</c>.</summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed record Property<T1, T2>
{
    private readonly Domain<T1> first;
    private readonly Domain<T2> second;
    private IReadOnlyList<(T1, T2)> examples = [];
    private Seed? seed;
    private int? tries;

    internal Property(Domain<T1> first, Domain<T2> second) => (this.first, this.second) = (first, second);

    /// <summary>An input to check before any random try, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T1, T2> Example(T1 one, T2 two) => this with { examples = [.. examples, (one, two)] };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T1, T2> Seed(ulong value) => this with { seed = new Seed(value) };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T1, T2> Tries(int count) => this with { tries = count };

    /// <summary>Runs the property now, as <see cref="Property{T}.Check"/> does.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Check(Action<T1, T2> check, [CallerMemberName] string test = "")
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(new Asked(
            test,
            source => [source.Draw(first, Label.Draw), source.Draw(second, Label.Draw)],
            values => check((T1)values[0]!, (T2)values[1]!),
            Names.Of(check),
            [.. examples.Select(example => new object?[] { example.Item1, example.Item2 })],
            seed,
            tries,
            check.Method.DeclaringType?.Assembly ?? Assembly.GetCallingAssembly())).Check();
    }
}

/// <summary>The names a check's parameters give its draws: <c>xs</c> in <c>xs => …</c>.</summary>
internal static class Names
{
    internal static IReadOnlyList<string?> Of(Delegate check) =>
        [.. check.Method.GetParameters().Select(parameter => parameter.Name is { Length: > 0 } name && !name.StartsWith('<') ? name : null)];
}
