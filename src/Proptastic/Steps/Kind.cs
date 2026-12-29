using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Stateful;

/// <summary>
/// A step's name, and how a failure shows and pins it: by its name, <c>Step("deposit", "alice",
/// 1L)</c>; for steps as records, as its one argument, the record itself; or, for a step a step
/// builder made, as the call of its pin method in <paramref name="Owner"/>, the type the step
/// builder wrote, <c>Deposit("alice", 1L)</c>.
/// </summary>
internal sealed record StepName(string Name, bool Record = false, string? Owner = null)
{
    /// <summary>
    /// A record step as a pin by name writes it, where the dialect names the action it does, as
    /// F#'s union case does: <c>Step("Deposit", Handle("account", 1), 1L)</c>; null elsewhere, or
    /// where an argument has no source form.
    /// </summary>
    private static Lazy<Spelled?> Named(object? value) =>
        Dialect.Current is { } dialect ? new(() => Named(dialect, value)) : Stateful.Said.Unnamed;

    /// <summary>The step by name <paramref name="dialect"/> writes for <paramref name="value"/>, spelled once a pin asks for it.</summary>
    private static Spelled? Named(Dialect dialect, object? value)
    {
        if (dialect.Action(value) is not { } action)
        {
            return null;
        }
        var written = action.Arguments.Select(Shown.Written).ToList();
        return NonNull.All(written) is { } every ? dialect.Step(action.Name, every) : null;
    }

    /// <summary>The step taking <paramref name="arguments"/>, as a failure shows it and pins it.</summary>
    internal Said Said(IReadOnlyList<object?> arguments)
    {
        if (Record)
        {
            var value = arguments[0];
            return new Said(Shown.Of(value), Shown.Written(value), Raw(value)) { ByName = false, Named = Named(value) };
        }
        var written = arguments.Select(argument => Written(argument, Owner is not null)).ToList();
        var source = NonNull.All(written) is not { } every
            ? null
            : Owner is null
            ? Dialect.Current?.Step(Name, [.. every])
                ?? new Items("Step(", [new Text(Escaping.Quoted(Name)), .. every], ")")
            : new Items(Name + "(", [.. every], ")");
        return new Said(Step(arguments, raw: false), source, Step(arguments, raw: true)) { ByName = Owner is null, Owner = Owner, Handles = arguments.Any(argument => argument is KeptHandle) };
    }

    /// <summary>
    /// The step taking <paramref name="arguments"/>, spelled once a failure shows it; or as drawn,
    /// where the step may change one of them as it's taken.
    /// </summary>
    internal SaidLater Later(IReadOnlyList<object?> arguments)
    {
        var later = new SaidLater(() => Said(arguments));
        if (!arguments.All(argument => argument is null or KeptHandle or Empty || Unchanging.Is(argument.GetType())))
        {
            _ = later.Said;
        }
        return later;
    }

    /// <summary>
    /// A record step's form for an event, its whole numbers in decimal: spelled only once a
    /// failure's event reads it where <paramref name="value"/> can't change, as a pass never does;
    /// as drawn otherwise, as the step may change it.
    /// </summary>
    private static Spelled Raw(object? value) =>
        value is not null && Unchanging.Is(value.GetType()) ? new Deferred(() => Shown.Decimal(value)) : new Text(Shown.Decimal(value));

    /// <summary>The step as a failure shows it, <c>deposit("alice", 1)</c>; or, <paramref name="raw"/>, its whole numbers in decimal.</summary>
    private Items Step(IReadOnlyList<object?> arguments, bool raw) =>
        new(Name + "(", [.. arguments.Select(argument => Showing(argument, raw))], ")");

    /// <summary>One argument as a failure shows it: a handle by its name and number, <c>account1</c>.</summary>
    internal static Spelled Showing(object? argument, bool raw) => argument switch
    {
        KeptHandle handle => new Text(handle.ToString()),
        Empty empty => new Text(empty.ToString()),
        _ => raw ? new Text(Shown.Decimal(argument)) : Shown.Of(argument),
    };

    /// <summary>
    /// One argument as a pin writes it: a handle as <c>Handle("account", 1)</c>, or, where a step
    /// builder wrote its pins, <paramref name="built"/>, by the reference it wrote,
    /// <c>Account(1)</c>; null where it has no source form.
    /// </summary>
    private static Spelled? Written(object? argument, bool built) => argument switch
    {
        KeptHandle handle when built => new Text($"{Reference(handle.Name)}({handle.Number})"),
        KeptHandle handle => new Text($"Handle({Escaping.Quoted(handle.Name)}, {handle.Number})"),
        Empty => null,
        _ => Shown.Written(argument),
    };

    /// <summary>The reference a step builder writes for the handles named <paramref name="name"/>: <c>Account</c> for <c>account</c>.</summary>
    internal static string Reference(string name) => char.ToUpperInvariant(name[0]) + name[1..];
}

/// <summary>
/// One step as drawn or pinned: which step, how a failure shows it, and how it's taken on a state,
/// its arguments resolved from the pool of the run taking it.
/// </summary>
internal sealed record DrawnStep<TState>(int Kind, SaidLater Later, Action<TState> Take)
{
    /// <summary>The step as a failure shows it.</summary>
    internal Said Said => Later.Said;

    /// <summary>The step's name, which a spec the steps follow compares.</summary>
    internal string Name { get; init; } = "";

    /// <summary>Its arguments as drawn, which a spec the steps follow compares.</summary>
    internal IReadOnlyList<object?> Arguments { get; init; } = [];

    /// <summary>What was drawn for it, or pinned, each argument as the step's precondition on them reads it.</summary>
    internal IReadOnlyList<object?> Drawn { get; init; } = [];
}

/// <summary>
/// A step as <c>.Step</c> gave it: its name, how it draws its arguments and how a pin gives them,
/// the types it takes, its precondition, and whether it draws from what the run has done.
/// </summary>
internal sealed record Kind<TState>(StepName Name, int Index, IReadOnlyList<Drawer> Parts, Action<TState, object?[]> Body)
{
    /// <summary>The step's precondition, if it has one.</summary>
    internal Func<TState, bool>? When { get; init; }

    /// <summary>Its precondition on what it drew too, as a step as a record has one for each value: F#'s <c>Steps.onlyWhen (fun state step -> …)</c>.</summary>
    internal Func<TState, IReadOnlyList<object?>, bool>? WhenDrawn { get; init; }

    /// <summary>The types of its arguments, as a pin that gives others is told: <c>(string, long)</c>.</summary>
    internal string Takes => "(" + string.Join(", ", Parts.Select(part => part.Takes)) + ")";

    /// <summary>Whether it draws from what the run has done.</summary>
    internal bool AsItGoes => Parts.Any(part => part.AsItGoes);

    /// <summary>Why it can't be taken: a mistake in an argument, the first said.</summary>
    internal string? Refusal => Parts.Select(part => part.Refusal).FirstOrDefault(refusal => refusal is not null);

    /// <summary>Whether the step's precondition holds of <paramref name="state"/>, as it does with none.</summary>
    internal bool Allows(TState state) => When?.Invoke(state) ?? true;

    /// <summary>Whether the step's preconditions hold of <paramref name="state"/> and what <paramref name="drawn"/> drew.</summary>
    internal bool Allows(TState state, DrawnStep<TState> drawn) => Allows(state) && Admits(state, drawn);

    /// <summary>Whether its precondition on what it drew holds of <paramref name="drawn"/> on <paramref name="state"/>, as it does with none.</summary>
    internal bool Admits(TState state, DrawnStep<TState> drawn) => WhenDrawn?.Invoke(state, drawn.Drawn) ?? true;

    /// <summary>
    /// The step drawn on the state <paramref name="drawing"/> holds, where its precondition allows
    /// it: null, drawing no arguments, where the state doesn't; null too, its arguments drawn,
    /// where what it drew doesn't.
    /// </summary>
    internal DrawnStep<TState>? Allowed(Source source, StepDrawing drawing)
    {
        var state = Untyped.As<TState>(drawing.State);
        if (!Allows(state))
        {
            return null;
        }
        var drawn = Draw(source, drawing);
        return Admits(state, drawn) ? drawn : null;
    }

    /// <summary>The step, its arguments drawn from <paramref name="source"/>, each in a span of its own.</summary>
    internal DrawnStep<TState> Draw(Source source, StepDrawing? drawing) =>
        Made([.. Parts.Select(part => source.Draw(Drawing(part, drawing), Label.Argument))]);

    /// <summary>The step a pin gives <paramref name="given"/> for; null where they aren't what it takes.</summary>
    internal DrawnStep<TState>? Pinned(IReadOnlyList<object?> given) =>
        given.Count == Parts.Count && Parts.Zip(given).All(pair => pair.First.Gives(pair.Second)) ? Made([.. given]) : null;

    /// <summary>The step as taken with <paramref name="drawn"/>, each argument resolved as it's taken.</summary>
    private DrawnStep<TState> Made(object?[] drawn)
    {
        var (name, arguments) = Name.Record && Dialect.Current?.Action(drawn[0]) is { } action ? action : (Name.Name, drawn);
        return new(Index, Name.Later(drawn), state => Body(state, [.. Parts.Select((part, place) => part.Resolve(drawn[place]))]))
        {
            Name = name,
            Arguments = arguments,
            Drawn = drawn,
        };
    }

    /// <summary>One argument's draw as a domain, so the source spans it as any draw.</summary>
    private static Domain<object?> Drawing(Drawer part, StepDrawing? drawing) => new Made<object?>(source => part.Draw(source, drawing));
}
