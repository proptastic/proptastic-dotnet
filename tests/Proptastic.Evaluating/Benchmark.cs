using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Proptastic.Evaluating;

/// <summary>What the harness asks of a benchmark's program, whatever its property is given.</summary>
/// <typeparam name="TInput">What a property is given, printed as the paper prints it.</typeparam>
/// <typeparam name="TKnown">What a search keeps between tasks.</typeparam>
internal interface IBenchmark<TInput, TKnown>
    where TInput : class, ILabels
{
    string Name { get; }

    /// <summary>Every how many tasks the everyday run shrinks one, from one seed, to stay quick.</summary>
    int Everyday { get; }

    /// <summary>How many tries it looks for a failure in, fewer than a person who measures gives it.</summary>
    int EverydayTries => 2_000;

    IReadOnlyList<Planted<TInput>> Tasks();

    /// <summary>The property's precondition.</summary>
    bool Valid(Planted<TInput> task, TInput input);

    /// <summary>Whether the property holds of <paramref name="input"/>, which is valid.</summary>
    bool Holds(Planted<TInput> task, TInput input);

    int Size(TInput input);

    TKnown Known();

    /// <summary>Every failure of the smallest size up to <paramref name="most"/> that has any.</summary>
    List<TInput>? Smallest(Planted<TInput> task, int most, TKnown known);

    /// <summary>
    /// The smallest failures of a task, as we found them before: where the paper prints none, or
    /// where a search for those tied with the printed one, which is first, takes too long.
    /// </summary>
    IReadOnlyList<TInput> Ours(Planted<TInput> task) => [];
}

/// <summary>
/// How a program's inputs are drawn, each way as a person would write it, and every run of
/// choices a way might draw a given input from, to tell whether shrinking could have reached it.
/// </summary>
/// <typeparam name="TInput">What a property is given.</typeparam>
/// <typeparam name="TWay">The ways to draw it.</typeparam>
internal interface IWays<TInput, TWay>
    where TInput : class
{
    /// <summary>What the task's property is given, drawn by <paramref name="way"/>: several draws, as its own arguments would be.</summary>
    Domain<TInput> Inputs(TWay way, Planted<TInput> task);

    /// <summary>Every run of choices <paramref name="way"/> might draw <paramref name="input"/> from.</summary>
    IEnumerable<ulong[]> Spellings(TWay way, Planted<TInput> task, TInput input);
}

/// <summary>A bug, a property it breaks, and the smallest failure the paper prints, if it found one.</summary>
/// <typeparam name="TInput">What the property is given.</typeparam>
internal sealed record Planted<TInput>(string Property, string Bug, TInput? Printed)
    where TInput : class
{
    /// <summary>The task on a line of a program's file: its property, bug and answer.</summary>
    internal static Planted<TInput> Read(string line, Func<string, TInput> answer)
    {
        var words = line.Split(' ', 3);
        return new(words[0], words[1], words[2] == "-" ? null : answer(words[2]));
    }

    public override string ToString() => $"{Property} {Bug}: {Printed}";
}

/// <summary>The lines of the answers' files, as Rust's benchmark has them.</summary>
internal static class Answers
{
    internal static IReadOnlyList<string> Lines(string file)
    {
        using var stream = typeof(Answers).Assembly.GetManifestResourceStream(file)
            ?? throw new InvalidOperationException($"no answers file {file}");
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split('\n').Where(line => line.Length > 0)];
    }

    /// <summary>The tasks on each line of <paramref name="file"/>.</summary>
    internal static List<Planted<TInput>> Tasks<TInput>(string file, Func<string, TInput> answer)
        where TInput : class =>
        [.. Lines(file).Select(line => Planted<TInput>.Read(line, answer))];

    /// <summary>The answers <paramref name="file"/> gives <paramref name="task"/>'s property and bug.</summary>
    internal static List<TInput> For<TInput>(string file, Planted<TInput> task, Func<string, TInput> answer)
        where TInput : class =>
        [.. Tasks(file, answer).Where(one => (one.Property, one.Bug) == (task.Property, task.Bug)).Select(one => one.Printed!)];
}

/// <summary>How a property's term is drawn.</summary>
internal enum TermWay
{
    /// <summary>Any term, by its type: the property's precondition rejects one that has no type.</summary>
    Any,

    /// <summary>Closed, well-typed terms only: a type first, then a term that has it.</summary>
    Valid,
}
