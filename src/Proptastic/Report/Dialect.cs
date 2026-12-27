using System;
using System.Collections.Generic;
using System.Threading;

namespace Proptastic.Report;

/// <summary>
/// The language a failure writes its values and its pin in, where the test isn't C#: so a
/// counterexample reads as the test's own code makes it, and a pin compiles where it's pasted.
/// C#'s rules are <see cref="Shown"/>'s own; another language's are a package's, such as
/// <c>Proptastic.FSharp</c>'s, spoken for the run its entry points start. A dialect takes the
/// values it has a form for and leaves the rest to C#'s rules, which call back into it for
/// what a value holds.
/// </summary>
// Its members are public, in an internal class only proptastic's own packages see, as F# can't
// override an internal member of another assembly.
internal abstract class Dialect
{
    private static readonly AsyncLocal<Dialect?> Speaking = new();

    /// <summary>The dialect of the run on this flow, or null for C#.</summary>
    internal static Dialect? Current => Speaking.Value;

    /// <summary><paramref name="dialect"/> spoken on this flow, and what it flows to, until the scope ends.</summary>
    internal static IDisposable Spoken(Dialect dialect)
    {
        var before = Speaking.Value;
        Speaking.Value = dialect;
        return new Scope(before);
    }

    /// <summary><paramref name="value"/> as a failure prints it; null where C#'s rules print it.</summary>
    public abstract Spelled? Of(object value);

    /// <summary>
    /// A null as a failure prints and a pin writes it, where it's a value of the dialect's own, as
    /// F#'s <c>None</c> is at run time; null where it's C#'s <c>null</c>.
    /// </summary>
    public abstract Spelled? Null();

    /// <summary>
    /// Whether the dialect writes <paramref name="value"/>, where C#'s rules don't;
    /// <paramref name="written"/> is its source, or null where it has no literal.
    /// </summary>
    public abstract bool Writes(object value, out Spelled? written);

    /// <summary>
    /// The pin of a property's input: <paramref name="values"/> as written, one for each draw,
    /// <paramref name="names"/> the name of each, null where it has none.
    /// </summary>
    public abstract Spelled Pin(IReadOnlyList<Spelled> values, IReadOnlyList<string?> names);

    /// <summary>The pin of an input with no source form: the seed that found it, and a comment saying so.</summary>
    public abstract string SeedPin(Seed seed);

    /// <summary>The pin of a stateful test's steps, each written as <see cref="Step"/> or as a record.</summary>
    public abstract Spelled Steps(IReadOnlyList<Spelled> steps);

    /// <summary>A step taken by its name, <paramref name="name"/>, with <paramref name="arguments"/> written.</summary>
    public abstract Spelled Step(string name, IReadOnlyList<Spelled> arguments);

    /// <summary>
    /// A record made by its constructor, of type <paramref name="type"/>, with
    /// <paramref name="arguments"/>, and its members <paramref name="initialized"/> set after it, as
    /// the dialect writes that; null where it's written as C# writes it, <c>new T(…) { … }</c>.
    /// </summary>
    public virtual Spelled? Made(string type, IReadOnlyList<Spelled> arguments, IReadOnlyList<Field> initialized) => null;

    /// <summary>
    /// How a run that gave up shows building values that meet a filter, a line of the dialect's
    /// code, on as many lines as it takes, combining two domains so every pair is ordered; null
    /// where it's C#'s.
    /// </summary>
    public virtual string? Combining => null;

    /// <summary>
    /// Whether <paramref name="value"/> is a value of the dialect's own, which a model's JSON (the
    /// <c>modelJson</c> binding, E15), or where <paramref name="tla"/> a spec's state, writes as
    /// the C# value <paramref name="plain"/>: an option as what it holds, a sum type's case as a C#
    /// variant is written, a map as a dictionary and a set as a set.
    /// </summary>
    public virtual bool Plain(object value, bool tla, out object? plain)
    {
        plain = null;
        return false;
    }

    /// <summary>
    /// The pin of steps on threads: <paramref name="first"/>, the steps taken before the threads,
    /// none where there were none, then <paramref name="threads"/>, each thread's; null where it's
    /// written as C# writes it, <c>.Example(First(…), Thread(…), Thread(…))</c>.
    /// </summary>
    public virtual Spelled? Parts(IReadOnlyList<Spelled> first, IReadOnlyList<IReadOnlyList<Spelled>> threads) => null;

    /// <summary>
    /// A step that kept one handle, <paramref name="handle"/>, shown as making it, what goes
    /// before the step, as the dialect declares a value; null where it's C#'s,
    /// <c>var account1 = </c>.
    /// </summary>
    public virtual string? Keeps(string handle) => null;

    /// <summary>
    /// What a pin that names a step by its name notes, where typed pins come from in the dialect,
    /// where <paramref name="handles"/> says whether the steps keep or take handles; empty where
    /// it has none for these steps; null where it's C#'s, <c>[StepBuilder]</c>.
    /// </summary>
    public virtual string? TypedPins(bool handles) => null;

    /// <summary>
    /// <paramref name="message"/>, a hint, a refusal or a suggestion of proptastic's own, with the
    /// C# words it names, <c>.Allow("slow", "…")</c>, in the dialect's.
    /// </summary>
    public virtual string Hint(string message) => message;

    /// <summary><paramref name="message"/> in the flow's dialect: as it is in C#.</summary>
    internal static string Hinted(string message) => Current?.Hint(message) ?? message;

    /// <summary>
    /// A step that's a value, <paramref name="value"/>, as a spec the steps follow names it: its
    /// action and arguments, where it's a value of the dialect's own that names one, as F#'s union
    /// case names its action and holds its arguments; null where it names none.
    /// </summary>
    public virtual (string Name, IReadOnlyList<object?> Arguments)? Action(object? value) => null;

    /// <summary>
    /// The value of <paramref name="type"/>, the steps as values drawn, that a step pinned by its
    /// name <paramref name="name"/> with <paramref name="arguments"/> names, as F#'s union case
    /// named so holds them; null where none is.
    /// </summary>
    public virtual object? Case(System.Type type, string name, IReadOnlyList<object?> arguments) => null;

    /// <summary>The flow's dialect as it was, put back when the scope ends.</summary>
    private sealed class Scope(Dialect? before) : IDisposable
    {
        public void Dispose() => Speaking.Value = before;
    }
}
