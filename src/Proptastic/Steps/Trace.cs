using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Stateful;

/// <summary>
/// One step as a failure shows it: for people, <c>withdraw("alice", 1)</c>, and as the source
/// that pins it, <c>Step("withdraw", "alice", 1L)</c>, null when an argument has no source form.
/// </summary>
/// <param name="Shown">The step for people.</param>
/// <param name="Source">The step as the source that pins it.</param>
/// <param name="Raw">The step as an event lists it, its whole numbers in decimal (decision 188).</param>
internal sealed record Said(Spelled Shown, Spelled? Source, Spelled Raw)
{
    /// <summary>
    /// Whether its pin names the step by its name, <c>Step("withdraw", …)</c>, so the pin line
    /// notes where typed pins come from; a record step pins as itself.
    /// </summary>
    internal bool ByName { get; init; } = true;

    /// <summary>
    /// A step as a record pinned by name, <c>Step("Deposit", …)</c>, for a pin that names other
    /// steps by theirs, as F#'s list of steps can't hold both; null where the dialect has no
    /// such form.
    /// </summary>
    internal Lazy<Spelled?> Named { get; init; } = Unnamed;

    /// <summary>No step by name: a step's own, or a record's where no dialect names it.</summary>
    internal static Lazy<Spelled?> Unnamed { get; } = new(() => null);

    /// <summary>
    /// <paramref name="taken"/>'s sources for one pin: where some are named and some records
    /// that can be named, every one by name, so the pin is one kind of step; else as they are.
    /// </summary>
    internal static List<Spelled?> Sources(IEnumerable<Said> taken)
    {
        var all = taken.ToList();
        var byName = all.Any(said => said.ByName) && all.Any(said => !said.ByName && said.Named.Value is not null);
        return [.. all.Select(said => byName && !said.ByName ? said.Named.Value : said.Source)];
    }

    /// <summary>Whether it takes a handle, or keeps one, so its steps can't be values a domain draws.</summary>
    internal bool Handles { get; init; }

    /// <summary>The type whose methods pin it, where a step builder wrote them, <c>Bank.BankingStep</c>; null for any other step.</summary>
    internal string? Owner { get; init; }

    /// <summary>The step's text as a failure shows it, or, <paramref name="raw"/>, as an event lists it.</summary>
    internal string Text(bool raw) => (raw ? Raw : Shown).Flat;

    /// <summary>
    /// The step as one that kept <paramref name="kept"/>, shown as making them:
    /// <c>var account1 = open()</c>, or in the run's dialect, F#'s <c>let account1 = open()</c>;
    /// or <c>open()  // keeps account1, account2</c> for several (decision 105). An event lists
    /// it as C# shows it, as it lists every value.
    /// </summary>
    internal Said Keeping(IReadOnlyList<KeptHandle> kept) =>
        kept.Count == 0 ? this : this with { Shown = Making(Shown, kept, Dialect.Current), Raw = Making(Raw, kept, null), Handles = true };

    private static Spelled Making(Spelled step, IReadOnlyList<KeptHandle> kept, Dialect? dialect) =>
        kept.Count == 1
            ? new Field(dialect?.Keeps(kept[0].ToString()) ?? $"var {kept[0]} = ", step)
            : new Text(step.Flat + "  // keeps " + string.Join(", ", kept));
}

/// <summary>
/// One step as a failure shows it, spelled once something reads it, as a pass never does: said by
/// <paramref name="spell"/>.
/// </summary>
internal sealed class SaidLater(Func<Said> spell)
{
    private Said? said;

    /// <summary>The step as a failure shows it.</summary>
    internal Said Said => said ??= spell();

    /// <summary>The step as one that kept <paramref name="kept"/>.</summary>
    internal SaidLater Keeping(IReadOnlyList<KeptHandle> kept) => kept.Count == 0 ? this : new(() => Said.Keeping(kept));
}

/// <summary>How a stateful test's run ended (decision 32).</summary>
internal enum Ending
{
    /// <summary>An invariant didn't hold, at the start or after the last step.</summary>
    Broke,
    /// <summary>The last step failed an assertion.</summary>
    Failed,
    /// <summary>The last step threw anything else (the <c>threw</c> binding, E11).</summary>
    Threw,
    /// <summary>The run left the spec it follows (decision 34).</summary>
    Spec,
}

/// <summary>
/// What a stateful test's run did up to its failure: the steps it took, in order, the last of them
/// the one that failed or after which an invariant broke; the state's text after it, when the
/// state has one (the <c>stateText</c> binding, E9); and how it ended. A skipped step isn't here,
/// so the steps replay as listed.
/// </summary>
internal sealed record Trace(IReadOnlyList<Said> Taken, string? State, Ending Ending, string? Invariant = null)
{
    /// <summary>Where the steps ran on threads, what they did, in place of the steps one at a time.</summary>
    internal Interleaving? Threads { get; init; }

    /// <summary>What keys a run that left a spec: the spec's name, <c>spec Reserve</c>, never its version.</summary>
    internal string? Key { get; init; }

    /// <summary>What the failure says once it's shown, beyond its message: a spec's, which may run TLC; null for any other.</summary>
    internal Func<string>? More { get; init; }

    /// <summary>What the pin line notes when it names a step by its name: typed pins come from the step builder (the <c>stepBuilder</c> binding, E12).</summary>
    internal const string TypedPins = "typed pins come from [StepBuilder]";

    /// <summary>
    /// The line under a step's own failure, <c>step 3 failed: withdraw("alice", 1)</c>, or
    /// <c>threw</c> for one that threw; null when an invariant broke, whose message says it all.
    /// </summary>
    internal string? Line => Ending switch
    {
        Ending.Failed => $"step {Taken.Count} failed: {Taken[^1].Shown.Flat}",
        Ending.Threw => $"step {Taken.Count} threw: {Taken[^1].Shown.Flat}",
        _ => null,
    };

    /// <summary>The steps numbered, a line each, and the state after the last where there's a text for it: what a failure shows under <c>shrunk steps:</c>.</summary>
    internal string Text(bool raw = false)
    {
        if (Threads is not null)
        {
            return Threads.Text(raw);
        }
        if (Taken.Count == 0)
        {
            return "(none: it failed at the start)";
        }
        var lines = Taken.Select((said, place) => $"{place + 1}. {said.Text(raw)}").ToList();
        if (State is not null)
        {
            lines[^1] += "    ← " + State;
        }
        return string.Join("\n", lines);
    }

    /// <summary>The pin line, <c>.Example(Step("deposit", "alice", 1L), …)</c>, to <paramref name="width"/>; null when an argument has no source form.</summary>
    internal string? Pin(int width)
    {
        if (Threads is not null)
        {
            return Threads.Pin(width);
        }
        var sources = Said.Sources(Taken);
        if (NonNull.All(sources) is not { } every)
        {
            return null;
        }
        Spelled pin = Dialect.Current is { } dialect
            ? dialect.Steps(every)
            : new Items(".Example(", every, ")");
        return pin.Rendered(0, 0, width);
    }

    /// <summary>
    /// What the pin line notes: where typed pins come from, when it names a step by its name; else,
    /// when it calls a step builder's pin methods, the <c>using static</c> they need (decision 105).
    /// </summary>
    internal string Note => Noted(Threads?.All ?? Taken);

    private static string Noted(IEnumerable<Said> taken) =>
        taken.Any(said => said.ByName) ? Dialect.Current?.TypedPins(taken.Any(said => said.Handles)) ?? TypedPins
        : taken.Select(said => said.Owner).FirstOrDefault(owner => owner is not null) is { } owner ? $"using static {owner};"
        : "";

    /// <summary>
    /// The message of an invariant that broke after <paramref name="taken"/>, or at the start when
    /// there are none: <c>invariant "money is conserved" broke after step 3: withdraw("alice", 1)</c>.
    /// </summary>
    internal static string Broke(string invariant, IReadOnlyList<Said> taken) =>
        taken.Count == 0
            ? $"invariant {Escaping.Quoted(invariant)} broke at the start"
            : $"invariant {Escaping.Quoted(invariant)} broke after step {taken.Count}: {taken[^1].Shown.Flat}";

    /// <summary>
    /// <paramref name="state"/>'s text where its type says it, by a <c>ToString</c> of its own, as
    /// a record's is, with what can't be seen escaped; null for any other state, as
    /// <c>object</c>'s text is only its type's name (the <c>stateText</c> binding, E9).
    /// </summary>
    internal static string? StateText(object? state)
    {
        var said = state?.GetType().GetMethod(nameof(ToString), Type.EmptyTypes)?.DeclaringType;
        if (state is null || said == typeof(object) || said == typeof(ValueType))
        {
            return null;
        }
        return Escaping.Visible(state.ToString() ?? "");
    }
}
