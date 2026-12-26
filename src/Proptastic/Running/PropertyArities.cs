using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Proptastic.Running;

namespace Proptastic;

/// <summary>A property of 2 draws, one from each domain, in order: <c>ForAll(Integers(), Strings()).Check((number, text) => …)</c>.</summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed partial record Property<T1, T2>
{
    private Chain chain;

    /// <summary>What the property says before its check, as another language's entry points run it.</summary>
    internal Chain Chained => chain;

    internal Property(Domain<T1> first, Domain<T2> second) => chain = Chain.Of(Drawing.Of(first), Drawing.Of(second));

    /// <summary>An input to check before any random try, one value for each draw, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T1, T2> Example(T1 firstValue, T2 secondValue) => this with { chain = chain.Example(firstValue, secondValue) };

    /// <summary>Inputs to check before any random try, in order, a tuple for each: the rows a test framework's own data feeds.</summary>
    public Property<T1, T2> Examples(IEnumerable<(T1, T2)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return this with { chain = rows.Aggregate(chain, (said, row) => said.Example(row.Item1, row.Item2)) };
    }

    /// <summary>Where the example before came from, as <see cref="Property{T}.Via(string)"/> says it.</summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    public Property<T1, T2> Via(string text) => this with { chain = chain.Via(text) };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T1, T2> Seed(ulong value) => this with { chain = chain with { Seed = new Seed(value) } };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T1, T2> Tries(int count) => this with { chain = chain with { Tries = count } };

    /// <summary>The key of the property's corpus, in place of its test's class and name, as <see cref="Property{T}.Id(string)"/> says it.</summary>
    public Property<T1, T2> Id(string name) => this with { chain = chain.Keyed(name) };

    /// <summary>Every value the draws can take, once each, in place of random tries, as <see cref="Property{T}.Exhaustively"/> says it.</summary>
    public Property<T1, T2> Exhaustively() => this with { chain = chain with { Exhaustively = true } };

    /// <summary>A health check that's fine for this property, and why, as <see cref="Property{T}.Allow(string, string)"/> says it.</summary>
    public Property<T1, T2> Allow(string check, string why) => this with { chain = chain.Allowing(check, why) };

    /// <summary>Runs the property now, as <see cref="Property{T}.Check(Action{T}, string, string, int)"/> does.</summary>
    public void Check(Action<T1, T2> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1)), (test, file, line))).Check();
    }

    /// <summary>Runs the property now with a check that awaits, as <see cref="Property{T}.CheckAsync(Func{T, Task}, string, string, int)"/> does.</summary>
    public Task CheckAsync(Func<T1, T2, Task> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        var asked = chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1)).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }
}

/// <summary>A property of 3 draws, one from each domain, in order: <c>ForAll(Integers(), Integers(), Integers()).Check((a, b, c) => …)</c>.</summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed record Property<T1, T2, T3>
{
    private Chain chain;

    /// <summary>What the property says before its check, as another language's entry points run it.</summary>
    internal Chain Chained => chain;

    internal Property(Domain<T1> first, Domain<T2> second, Domain<T3> third) => chain = Chain.Of(Drawing.Of(first), Drawing.Of(second), Drawing.Of(third));

    /// <summary>An input to check before any random try, one value for each draw, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T1, T2, T3> Example(T1 firstValue, T2 secondValue, T3 thirdValue) => this with { chain = chain.Example(firstValue, secondValue, thirdValue) };

    /// <summary>Inputs to check before any random try, in order, a tuple for each: the rows a test framework's own data feeds.</summary>
    public Property<T1, T2, T3> Examples(IEnumerable<(T1, T2, T3)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return this with { chain = rows.Aggregate(chain, (said, row) => said.Example(row.Item1, row.Item2, row.Item3)) };
    }

    /// <summary>Where the example before came from, as <see cref="Property{T}.Via(string)"/> says it.</summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    public Property<T1, T2, T3> Via(string text) => this with { chain = chain.Via(text) };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T1, T2, T3> Seed(ulong value) => this with { chain = chain with { Seed = new Seed(value) } };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T1, T2, T3> Tries(int count) => this with { chain = chain with { Tries = count } };

    /// <summary>The key of the property's corpus, in place of its test's class and name, as <see cref="Property{T}.Id(string)"/> says it.</summary>
    public Property<T1, T2, T3> Id(string name) => this with { chain = chain.Keyed(name) };

    /// <summary>Every value the draws can take, once each, in place of random tries, as <see cref="Property{T}.Exhaustively"/> says it.</summary>
    public Property<T1, T2, T3> Exhaustively() => this with { chain = chain with { Exhaustively = true } };

    /// <summary>A health check that's fine for this property, and why, as <see cref="Property{T}.Allow(string, string)"/> says it.</summary>
    public Property<T1, T2, T3> Allow(string check, string why) => this with { chain = chain.Allowing(check, why) };

    /// <summary>Runs the property now, as <see cref="Property{T}.Check(Action{T}, string, string, int)"/> does.</summary>
    public void Check(Action<T1, T2, T3> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2)), (test, file, line))).Check();
    }

    /// <summary>Runs the property now with a check that awaits, as <see cref="Property{T}.CheckAsync(Func{T, Task}, string, string, int)"/> does.</summary>
    public Task CheckAsync(Func<T1, T2, T3, Task> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        var asked = chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2)).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }
}

/// <summary>A property of 4 draws, one from each domain, in order: <c>ForAll(…4 domains…).Check((a, b, c, d) => …)</c>.</summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed record Property<T1, T2, T3, T4>
{
    private Chain chain;

    /// <summary>What the property says before its check, as another language's entry points run it.</summary>
    internal Chain Chained => chain;

    internal Property(Domain<T1> first, Domain<T2> second, Domain<T3> third, Domain<T4> fourth) => chain = Chain.Of(Drawing.Of(first), Drawing.Of(second), Drawing.Of(third), Drawing.Of(fourth));

    /// <summary>An input to check before any random try, one value for each draw, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T1, T2, T3, T4> Example(T1 firstValue, T2 secondValue, T3 thirdValue, T4 fourthValue) => this with { chain = chain.Example(firstValue, secondValue, thirdValue, fourthValue) };

    /// <summary>Inputs to check before any random try, in order, a tuple for each: the rows a test framework's own data feeds.</summary>
    public Property<T1, T2, T3, T4> Examples(IEnumerable<(T1, T2, T3, T4)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return this with { chain = rows.Aggregate(chain, (said, row) => said.Example(row.Item1, row.Item2, row.Item3, row.Item4)) };
    }

    /// <summary>Where the example before came from, as <see cref="Property{T}.Via(string)"/> says it.</summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    public Property<T1, T2, T3, T4> Via(string text) => this with { chain = chain.Via(text) };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T1, T2, T3, T4> Seed(ulong value) => this with { chain = chain with { Seed = new Seed(value) } };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T1, T2, T3, T4> Tries(int count) => this with { chain = chain with { Tries = count } };

    /// <summary>The key of the property's corpus, in place of its test's class and name, as <see cref="Property{T}.Id(string)"/> says it.</summary>
    public Property<T1, T2, T3, T4> Id(string name) => this with { chain = chain.Keyed(name) };

    /// <summary>Every value the draws can take, once each, in place of random tries, as <see cref="Property{T}.Exhaustively"/> says it.</summary>
    public Property<T1, T2, T3, T4> Exhaustively() => this with { chain = chain with { Exhaustively = true } };

    /// <summary>A health check that's fine for this property, and why, as <see cref="Property{T}.Allow(string, string)"/> says it.</summary>
    public Property<T1, T2, T3, T4> Allow(string check, string why) => this with { chain = chain.Allowing(check, why) };

    /// <summary>Runs the property now, as <see cref="Property{T}.Check(Action{T}, string, string, int)"/> does.</summary>
    public void Check(Action<T1, T2, T3, T4> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2), values.At<T4>(3)), (test, file, line))).Check();
    }

    /// <summary>Runs the property now with a check that awaits, as <see cref="Property{T}.CheckAsync(Func{T, Task}, string, string, int)"/> does.</summary>
    public Task CheckAsync(Func<T1, T2, T3, T4, Task> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        var asked = chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2), values.At<T4>(3)).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }
}

/// <summary>A property of 5 draws, one from each domain, in order: <c>ForAll(…5 domains…).Check((a, b, c, d, e) => …)</c>.</summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed record Property<T1, T2, T3, T4, T5>
{
    private Chain chain;

    /// <summary>What the property says before its check, as another language's entry points run it.</summary>
    internal Chain Chained => chain;

    internal Property(Domain<T1> first, Domain<T2> second, Domain<T3> third, Domain<T4> fourth, Domain<T5> fifth) => chain = Chain.Of(Drawing.Of(first), Drawing.Of(second), Drawing.Of(third), Drawing.Of(fourth), Drawing.Of(fifth));

    /// <summary>An input to check before any random try, one value for each draw, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T1, T2, T3, T4, T5> Example(T1 firstValue, T2 secondValue, T3 thirdValue, T4 fourthValue, T5 fifthValue) => this with { chain = chain.Example(firstValue, secondValue, thirdValue, fourthValue, fifthValue) };

    /// <summary>Inputs to check before any random try, in order, a tuple for each: the rows a test framework's own data feeds.</summary>
    public Property<T1, T2, T3, T4, T5> Examples(IEnumerable<(T1, T2, T3, T4, T5)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return this with { chain = rows.Aggregate(chain, (said, row) => said.Example(row.Item1, row.Item2, row.Item3, row.Item4, row.Item5)) };
    }

    /// <summary>Where the example before came from, as <see cref="Property{T}.Via(string)"/> says it.</summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    public Property<T1, T2, T3, T4, T5> Via(string text) => this with { chain = chain.Via(text) };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T1, T2, T3, T4, T5> Seed(ulong value) => this with { chain = chain with { Seed = new Seed(value) } };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T1, T2, T3, T4, T5> Tries(int count) => this with { chain = chain with { Tries = count } };

    /// <summary>The key of the property's corpus, in place of its test's class and name, as <see cref="Property{T}.Id(string)"/> says it.</summary>
    public Property<T1, T2, T3, T4, T5> Id(string name) => this with { chain = chain.Keyed(name) };

    /// <summary>Every value the draws can take, once each, in place of random tries, as <see cref="Property{T}.Exhaustively"/> says it.</summary>
    public Property<T1, T2, T3, T4, T5> Exhaustively() => this with { chain = chain with { Exhaustively = true } };

    /// <summary>A health check that's fine for this property, and why, as <see cref="Property{T}.Allow(string, string)"/> says it.</summary>
    public Property<T1, T2, T3, T4, T5> Allow(string check, string why) => this with { chain = chain.Allowing(check, why) };

    /// <summary>Runs the property now, as <see cref="Property{T}.Check(Action{T}, string, string, int)"/> does.</summary>
    public void Check(Action<T1, T2, T3, T4, T5> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2), values.At<T4>(3), values.At<T5>(4)), (test, file, line))).Check();
    }

    /// <summary>Runs the property now with a check that awaits, as <see cref="Property{T}.CheckAsync(Func{T, Task}, string, string, int)"/> does.</summary>
    public Task CheckAsync(Func<T1, T2, T3, T4, T5, Task> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        var asked = chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2), values.At<T4>(3), values.At<T5>(4)).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }
}

/// <summary>A property of 6 draws, one from each domain, in order: <c>ForAll(…6 domains…).Check((a, b, c, d, e, f) => …)</c>.</summary>
// Property is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed record Property<T1, T2, T3, T4, T5, T6>
{
    private Chain chain;

    /// <summary>What the property says before its check, as another language's entry points run it.</summary>
    internal Chain Chained => chain;

    internal Property(Domain<T1> first, Domain<T2> second, Domain<T3> third, Domain<T4> fourth, Domain<T5> fifth, Domain<T6> sixth) => chain = Chain.Of(Drawing.Of(first), Drawing.Of(second), Drawing.Of(third), Drawing.Of(fourth), Drawing.Of(fifth), Drawing.Of(sixth));

    /// <summary>An input to check before any random try, one value for each draw, as a failure's <c>pin it</c> line writes it.</summary>
    public Property<T1, T2, T3, T4, T5, T6> Example(T1 firstValue, T2 secondValue, T3 thirdValue, T4 fourthValue, T5 fifthValue, T6 sixthValue) => this with { chain = chain.Example(firstValue, secondValue, thirdValue, fourthValue, fifthValue, sixthValue) };

    /// <summary>Inputs to check before any random try, in order, a tuple for each: the rows a test framework's own data feeds.</summary>
    public Property<T1, T2, T3, T4, T5, T6> Examples(IEnumerable<(T1, T2, T3, T4, T5, T6)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return this with { chain = rows.Aggregate(chain, (said, row) => said.Example(row.Item1, row.Item2, row.Item3, row.Item4, row.Item5, row.Item6)) };
    }

    /// <summary>Where the example before came from, as <see cref="Property{T}.Via(string)"/> says it.</summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    public Property<T1, T2, T3, T4, T5, T6> Via(string text) => this with { chain = chain.Via(text) };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public Property<T1, T2, T3, T4, T5, T6> Seed(ulong value) => this with { chain = chain with { Seed = new Seed(value) } };

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public Property<T1, T2, T3, T4, T5, T6> Tries(int count) => this with { chain = chain with { Tries = count } };

    /// <summary>The key of the property's corpus, in place of its test's class and name, as <see cref="Property{T}.Id(string)"/> says it.</summary>
    public Property<T1, T2, T3, T4, T5, T6> Id(string name) => this with { chain = chain.Keyed(name) };

    /// <summary>Every value the draws can take, once each, in place of random tries, as <see cref="Property{T}.Exhaustively"/> says it.</summary>
    public Property<T1, T2, T3, T4, T5, T6> Exhaustively() => this with { chain = chain with { Exhaustively = true } };

    /// <summary>A health check that's fine for this property, and why, as <see cref="Property{T}.Allow(string, string)"/> says it.</summary>
    public Property<T1, T2, T3, T4, T5, T6> Allow(string check, string why) => this with { chain = chain.Allowing(check, why) };

    /// <summary>Runs the property now, as <see cref="Property{T}.Check(Action{T}, string, string, int)"/> does.</summary>
    public void Check(Action<T1, T2, T3, T4, T5, T6> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        new Run(chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2), values.At<T4>(3), values.At<T5>(4), values.At<T6>(5)), (test, file, line))).Check();
    }

    /// <summary>Runs the property now with a check that awaits, as <see cref="Property{T}.CheckAsync(Func{T, Task}, string, string, int)"/> does.</summary>
    public Task CheckAsync(Func<T1, T2, T3, T4, T5, T6, Task> check, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(check);
        var asked = chain.Asked(check, values => check(values.At<T1>(0), values.At<T2>(1), values.At<T3>(2), values.At<T4>(3), values.At<T5>(4), values.At<T6>(5)).GetAwaiter().GetResult(), (test, file, line));
        return Task.Run(new Run(asked).Check);
    }
}
