using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Proptastic.Report;
using Proptastic.Stateful;

namespace Proptastic;

/// <summary>
/// Values a step makes that later steps use, such as an account it opens, named for what they
/// are: <c>var accounts = Handles&lt;long&gt;("account")</c>. A step keeps one with
/// <c>accounts.Keep(bank.Open())</c>; in another step's arguments, <c>.Step("deposit", accounts,
/// Amounts(), …)</c>, the handles draw one the run kept and hasn't dropped, as one choice among
/// the live ones in the order they were kept, the first the simplest. A step with none to draw is
/// skipped, as one whose precondition doesn't hold, so shrinking that deletes the step that kept
/// one makes the steps that used it use another, or skips them. A failure names each by its name
/// and its number, <c>var account1 = open()</c> then <c>deposit(account1, 1)</c>, and pins it
/// <c>Handle("account", 1)</c>. On threads, a thread draws the handles the first steps kept.
/// </summary>
/// <typeparam name="T">The values kept.</typeparam>
// Handles is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed partial class Handles<T> : Argument<T>
{
    private readonly string name;

    internal Handles(string name) => this.name = name;

    /// <summary>
    /// Keeps <paramref name="value"/>, which the step being taken made, for later steps to draw,
    /// and returns it: <c>accounts.Keep(bank.Open())</c>. Outside a step it keeps nothing.
    /// </summary>
    /// <example>
    /// <code>
    /// var accounts = Handles&lt;int>("account");
    /// var bank = Steps(() => new List&lt;long>())
    ///     .Step("open", balances =>
    ///     {
    ///         balances.Add(0);
    ///         accounts.Keep(balances.Count - 1);
    ///     })
    ///     .Step("deposit", accounts, Integers&lt;long>().AtLeast(1).AtMost(100),
    ///         (balances, account, cents) => balances[account] += cents)
    ///     .Invariant("one balance an account", balances => balances.Count >= 0);
    /// ForAll(bank).Check();
    /// </code>
    /// </example>
    public T Keep(T value)
    {
        Pool.Current?.Keep(value, name);
        return value;
    }

    /// <summary>
    /// The step being taken is done with <paramref name="value"/>, such as an account it closed:
    /// each live handle holding a value equal to it goes, by <c>Equals</c>, and no later step draws
    /// it. Outside a step it does nothing.
    /// </summary>
    /// <example>
    /// <code>
    /// var accounts = Handles&lt;int>("account");
    /// var bank = Steps(() => (Open: new HashSet&lt;int>(), Next: new int[1]))
    ///     .Step("open", held =>
    ///     {
    ///         held.Open.Add(held.Next[0]);
    ///         accounts.Keep(held.Next[0]++);
    ///     })
    ///     .Step("close", accounts, (held, account) =>
    ///     {
    ///         Assert.True(held.Open.Remove(account));
    ///         accounts.Drop(account);
    ///     });
    /// ForAll(bank).Check();
    /// </code>
    /// </example>
    public void Drop(T value) => Pool.Current?.Drop(name, kept => EqualityComparer<T>.Default.Equals(Untyped.As<T>(kept), value));

    Drawer Argument<T>.Drawer(Type state) =>
        new(Drawn, Resolved, nameof(KeptHandle), given => given is KeptHandle)
        {
            AsItGoes = true,
            Refusal = Word().IsMatch(name)
                ? null
                : "handles are named as a word a number can follow, such as \"account\": " + Escaping.Quoted(name),
        };

    /// <summary>What <see cref="Live"/> draws, where a step is drawn; null where none is.</summary>
    private KeptHandle? Drawn(Source source, StepDrawing? drawing) => drawing is null ? null : Live(source, drawing);

    /// <summary>One of the live handles, by a choice among them, the first kept the simplest; with none live, a handle that names none, so the step is skipped.</summary>
    private KeptHandle Live(Source source, StepDrawing drawing)
    {
        var live = drawing.Pool.Live(name);
        var pick = (int)source.Choice((ulong)Math.Max(live.Count - 1, 0));
        return new KeptHandle(name, live.Count == 0 ? 0 : live[pick]);
    }

    /// <summary>
    /// The handles as a domain, drawn inside a step's own domain, as F#'s steps as values draw
    /// theirs: one live handle, as in an argument's place; it refuses where no step is drawn.
    /// </summary>
    internal Domain<KeptHandle> Drawing() =>
        Properties.Domain(source => StepDrawing.Current is { } drawing
            ? Live(source, drawing)
            : throw new InvalidOperationException($"proptastic: the handles {Escaping.Quoted(name)} are drawn by steps, in a step's argument or a step as a value"));

    /// <summary>The value <paramref name="drawn"/>, a handle, names in the pool of the step being taken; it throws <see cref="NotLive"/> while it isn't.</summary>
    internal object? Resolved(object? drawn)
    {
        if (drawn is not KeptHandle handle || Pool.Current?.Value(handle) is not { } kept)
        {
            throw new NotLive();
        }
        return kept.Value is T or null ? kept.Value : throw new HandleTypes(name, kept.Value, typeof(T));
    }

    /// <summary>A letter, then letters, digits or underscores, not ending in a digit.</summary>
    [GeneratedRegex("^(?<word>[A-Za-z](?:[A-Za-z0-9_]*[A-Za-z_])?)$")]
    internal static partial Regex Word();
}

/// <summary>
/// A handle a step drew, or a pin names: the <paramref name="Number"/>th value the handles named
/// <paramref name="Name"/> kept in the run, from 1. Shown <c>account1</c>, pinned
/// <c>Handle("account", 1)</c>.
/// </summary>
/// <param name="Name">The handles' name.</param>
/// <param name="Number">Which of them, from 1.</param>
public sealed record KeptHandle(string Name, int Number)
{
    /// <summary>How a failure shows it: its name and its number, <c>account1</c>.</summary>
    public override string ToString() => Name + Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public static partial class Properties
{
    /// <summary>
    /// Values steps make that later steps use, named <paramref name="name"/>, a word a number can
    /// follow: <c>var accounts = Handles&lt;long&gt;("account")</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// var accounts = Handles&lt;int>("account");
    /// var bank = Steps(() => new List&lt;long>())
    ///     .Step("open", balances =>
    ///     {
    ///         balances.Add(0);
    ///         accounts.Keep(balances.Count - 1);
    ///     })
    ///     .Step("deposit", accounts, Integers&lt;long>().AtLeast(1).AtMost(100),
    ///         (balances, account, cents) => balances[account] += cents)
    ///     .Invariant("no balance below zero", balances => balances.All(cents => cents >= 0));
    /// ForAll(bank).Check();
    /// </code>
    /// </example>
    public static Handles<T> Handles<T>(string name) => new(name);

    /// <summary>
    /// The handle the handles named <paramref name="name"/> kept <paramref name="number"/>th in the
    /// run, from 1, as a pin names an argument a step drew from handles:
    /// <c>Step("deposit", Handle("account", 1), 5L)</c>. A replay takes its own run's value kept
    /// under that number, and skips the step while it hasn't kept one.
    /// </summary>
    /// <example>
    /// <code>
    /// var accounts = Handles&lt;int>("account");
    /// var bank = Steps(() => new List&lt;long>())
    ///     .Step("open", balances =>
    ///     {
    ///         balances.Add(0);
    ///         accounts.Keep(balances.Count - 1);
    ///     })
    ///     .Step("deposit", accounts, Integers&lt;long>().AtLeast(1).AtMost(100),
    ///         (balances, account, cents) => balances[account] += cents)
    ///     .Invariant("no balance below zero", balances => balances.All(cents => cents >= 0));
    /// ForAll(bank).Tries(0)
    ///     .Example(Step("open"), Step("deposit", Handle("account", 1), 5L))
    ///     .Check();
    /// </code>
    /// </example>
    public static KeptHandle Handle(string name, int number) => new(name, number);
}
