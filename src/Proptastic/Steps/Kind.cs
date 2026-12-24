using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Stateful;

/// <summary>
/// A step's name, and how a failure shows and pins it: by its name, <c>Step("deposit", "alice",
/// 1L)</c>, or, for steps as records, as its one argument, the record itself.
/// </summary>
internal sealed record StepName(string Name, bool Record = false)
{
    /// <summary>The step taking <paramref name="arguments"/>, as a failure shows it and pins it.</summary>
    internal Said Said(IReadOnlyList<object?> arguments)
    {
        if (Record)
        {
            var value = arguments[0];
            return new Said(Shown.Of(value), Shown.Written(value), new Text(Shown.Decimal(value))) { ByName = false };
        }
        var written = arguments.Select(Written).ToList();
        var source = written.Any(argument => argument is null)
            ? null
            : new Items("Step(", [new Text(Escaping.Quoted(Name)), .. written.Select(argument => argument!)], ")");
        return new Said(Step(arguments, raw: false), source, Step(arguments, raw: true));
    }

    /// <summary>The step as a failure shows it, <c>deposit("alice", 1)</c>; or, <paramref name="raw"/>, its whole numbers in decimal.</summary>
    private Items Step(IReadOnlyList<object?> arguments, bool raw) =>
        new(Name + "(", [.. arguments.Select(argument => Showing(argument, raw))], ")");

    /// <summary>One argument as a failure shows it: a handle by its name and number, <c>account1</c>.</summary>
    internal static Spelled Showing(object? argument, bool raw) => argument switch
    {
        KeptHandle or Empty => new Text(argument.ToString()!),
        _ => raw ? new Text(Shown.Decimal(argument)) : Shown.Of(argument),
    };

    /// <summary>One argument as a pin writes it: a handle as <c>Handle("account", 1)</c>; null where it has no source form.</summary>
    private static Spelled? Written(object? argument) => argument switch
    {
        KeptHandle handle => new Text($"Handle({Escaping.Quoted(handle.Name)}, {handle.Number})"),
        Empty => null,
        _ => Shown.Written(argument),
    };
}

/// <summary>
/// One step as drawn or pinned: which step, how a failure shows it, and how it's taken on a state,
/// its arguments resolved from the pool of the run taking it.
/// </summary>
internal sealed record DrawnStep<TState>(int Kind, Said Said, Action<TState> Take)
{
    /// <summary>The step's name, which a spec the steps follow compares.</summary>
    internal string Name { get; init; } = "";

    /// <summary>Its arguments as drawn, which a spec the steps follow compares.</summary>
    internal IReadOnlyList<object?> Arguments { get; init; } = [];
}

/// <summary>
/// A step as <c>.Step</c> gave it: its name, how it draws its arguments and how a pin gives them,
/// the types it takes, its precondition, and whether it draws from what the run has done.
/// </summary>
internal sealed record Kind<TState>(StepName Name, int Index, IReadOnlyList<Drawer> Parts, Action<TState, object?[]> Body)
{
    /// <summary>The step's precondition, if it has one.</summary>
    internal Func<TState, bool>? When { get; init; }

    /// <summary>The types of its arguments, as a pin that gives others is told: <c>(string, long)</c>.</summary>
    internal string Takes => "(" + string.Join(", ", Parts.Select(part => part.Takes)) + ")";

    /// <summary>Whether it draws from what the run has done.</summary>
    internal bool AsItGoes => Parts.Any(part => part.AsItGoes);

    /// <summary>Why it can't be taken: a mistake in an argument, the first said.</summary>
    internal string? Refusal => Parts.Select(part => part.Refusal).FirstOrDefault(refusal => refusal is not null);

    /// <summary>Whether the step's precondition holds of <paramref name="state"/>, as it does with none.</summary>
    internal bool Allows(TState state) => When?.Invoke(state) ?? true;

    /// <summary>The step, its arguments drawn from <paramref name="source"/>, each in a span of its own.</summary>
    internal DrawnStep<TState> Draw(Source source, StepDrawing? drawing) =>
        Made([.. Parts.Select(part => source.Draw(Drawing(part, drawing), Label.Argument))]);

    /// <summary>The step a pin gives <paramref name="given"/> for; null where they aren't what it takes.</summary>
    internal DrawnStep<TState>? Pinned(IReadOnlyList<object?> given) =>
        given.Count == Parts.Count && Parts.Zip(given).All(pair => pair.First.Gives(pair.Second)) ? Made([.. given]) : null;

    /// <summary>The step as taken with <paramref name="drawn"/>, each argument resolved as it's taken.</summary>
    private DrawnStep<TState> Made(object?[] drawn) =>
        new(Index, Name.Said(drawn), state => Body(state, [.. Parts.Select((part, place) => part.Resolve(drawn[place]))]))
        {
            Name = Name.Name,
            Arguments = drawn,
        };

    /// <summary>One argument's draw as a domain, so the source spans it as any draw.</summary>
    private static Domain<object?> Drawing(Drawer part, StepDrawing? drawing) => new Made<object?>(source => part.Draw(source, drawing));
}
