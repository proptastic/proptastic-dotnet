using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Proptastic.Files;
using Proptastic.Modelling;
using Proptastic.Report;
using Proptastic.Running;

namespace Proptastic;

public sealed partial record Property<T>
{
    private ImmutableList<Unreachable> unreachable = [];

    /// <summary>
    /// Says an outcome of the model the property follows can't come up for what's drawn, and why:
    /// <c>.Unreachable("breach", "these orders are all far below the limit")</c>. A pass prints the
    /// reason, and the run fails if the outcome comes up after all.
    /// </summary>
    /// <example>
    /// <code>
    /// var orders = ForAll(Integers().AtLeast(1).AtMost(100))
    ///     .Unreachable("breach", "these orders are all far below the limit");
    /// orders.Check(order => Assert.InRange(order, 1, 100));
    /// // orders.Follows(model, order => …) fails a pass in which a "breach" came up.
    /// </code>
    /// </example>
    public Property<T> Unreachable(string outcome, string reason) => this with { unreachable = unreachable.Add(new(outcome, reason)) };

    /// <summary>
    /// Runs the property against <paramref name="model"/>, in place of <c>Check</c>: each try's
    /// values go to the model, as an array of its draws in a model's JSON, and to
    /// <paramref name="answer"/>, the code's answer, which must be the one the model gives. A try
    /// where they differ fails, shrinking as any failure does, <c>model &lt;name&gt; said &lt;X&gt;,
    /// code said &lt;Y&gt; (outcome &lt;o&gt;)</c>. A pass fails too when an outcome the model names
    /// never came up and <c>.Unreachable</c> doesn't say why, or one it names came up; otherwise
    /// it prints what it followed, how often each outcome came up, and how sure it is. The model
    /// runs once for the property's every try. A <c>Lean(…)</c> model whose program can't start
    /// skips the test, naming the model and how to build it; under <c>CI</c>, or where
    /// <c>PROPTASTIC_MODEL_UNAVAILABLE_SKIP=off</c>, it fails it.
    /// </summary>
    public void Follows<TAnswer>(Model model, Func<T, TAnswer> answer, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(answer);
        Follows(asked => Follow.Starting(asked, model), answer, (test, file, line));
    }

    /// <summary>Runs <paramref name="asked"/> against <paramref name="model"/>, the code's answer to each try <paramref name="answer"/>'s: as another language's entry points follow one.</summary>
    internal void Followed(Asked asked, Model model, Func<object?[], object?> answer) =>
        Follow.Run(asked, (started => Follow.Starting(started, model), ModelSkip.Skip), unreachable, answer);

    /// <summary><see cref="Follows{TAnswer}(Model, Func{T, TAnswer}, string, string, int)"/>, its model the one <paramref name="start"/> starts.</summary>
    internal void Follows<TAnswer>(Func<Asked, ModelSession> start, Func<T, TAnswer> answer, (string Test, string File, int Line) at, Action<string>? skip = null) =>
        Follow.Run(chain.Asked(answer, _ => { }, at), (start, skip ?? ModelSkip.Skip), unreachable, values => answer(values.At<T>(0)));
}

public sealed partial record Property<T1, T2>
{
    private ImmutableList<Unreachable> unreachable = [];

    /// <summary>Says an outcome of the model the property follows can't come up, and why, as <see cref="Property{T}.Unreachable"/> does.</summary>
    public Property<T1, T2> Unreachable(string outcome, string reason) => this with { unreachable = unreachable.Add(new(outcome, reason)) };

    /// <summary>Runs the property against <paramref name="model"/>, as <see cref="Property{T}.Follows{TAnswer}(Model, Func{T, TAnswer}, string, string, int)"/> does.</summary>
    public void Follows<TAnswer>(Model model, Func<T1, T2, TAnswer> answer, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(answer);
        var asked = chain.Asked(answer, _ => { }, (test, file, line));
        Followed(asked, model, values => answer(values.At<T1>(0), values.At<T2>(1)));
    }

    /// <summary>Runs <paramref name="asked"/> against <paramref name="model"/>, as <see cref="Property{T}.Followed"/> does.</summary>
    internal void Followed(Asked asked, Model model, Func<object?[], object?> answer) =>
        Follow.Run(asked, (started => Follow.Starting(started, model), ModelSkip.Skip), unreachable, answer);
}

/// <summary>A property run against a model: its session started, each try asked of it, and the model stopped once the run is done.</summary>
internal static class Follow
{
    /// <summary>Runs <paramref name="asked"/> following the model <paramref name="model"/> starts, skipping as it says where a Lean model can't start, the code's answer to each try <paramref name="answer"/>.</summary>
    internal static void Run(
        Asked asked, (Func<Asked, ModelSession> Start, Action<string> Skip) model, ImmutableList<Unreachable> unreachable, Func<object?[], object?> answer)
    {
        Setting.CheckAll();
        if (Started(asked, unreachable, () => model.Start(asked), model.Skip) is not { } following)
        {
            return;
        }
        try
        {
            var body = (object?[] values) => following.Tried(values, Input(values, asked), () => answer(values));
            new Running.Run(asked with { Body = body, Following = following }).Check();
        }
        finally
        {
            if (following.Session.Close() is { } warning)
            {
                Printed.Error.WriteLine(warning);
            }
        }
    }

    /// <summary>
    /// <paramref name="model"/> started in the test project's folder, the one its project file
    /// is in, else the folder the tests run in; a Lean model named without a path is in
    /// <c>models/lean</c> there, or under <c>PROPTASTIC_MODELS</c>.
    /// </summary>
    internal static ModelSession Starting(Asked asked, Model model)
    {
        var root = Projects.Of(asked.At.Path, Path.GetDirectoryName(asked.Tests.Location) ?? "") ?? Directory.GetCurrentDirectory();
        var models = Path.Combine(root, Setting.Models.Said() ?? "models");
        return Modelling.Starting.Started(model, root, models);
    }

    /// <summary>The model <paramref name="start"/> starts, followed; null where a Lean model that can't start skips the test, as decision 179 says.</summary>
    internal static Following? Started(Asked asked, ImmutableList<Unreachable> unreachable, Func<ModelSession> start, Action<string> skip)
    {
        try
        {
            return new Following(start(), unreachable);
        }
        catch (ModelFailure unstarted) when (unstarted.Unstarted is { } lean && Skips())
        {
            skip(lean.Line(asked.Shown));
            return null;
        }
        catch (ModelFailure failed)
        {
            throw new PropertyFailedException(failed.Message, failed);
        }
    }

    /// <summary>Whether a Lean model that can't start skips the test: not under <c>CI</c>, nor where <c>PROPTASTIC_MODEL_UNAVAILABLE_SKIP=off</c>.</summary>
    private static bool Skips() =>
        Setting.ModelUnavailableSkip.Checked() is not "off" && string.IsNullOrEmpty(Settings.Said("CI"));

    /// <summary>A try's input as a pass's event keeps the smallest for each outcome: each value shown a comma apart, named as the failure names it.</summary>
    private static string Input(object?[] values, Asked asked) =>
        string.Join(", ", values.Select((value, place) => asked.Names.ElementAtOrDefault(place) is { } name
            ? new Field(name + " = ", Shown.Of(value)).Flat
            : Shown.Of(value).Flat));
}
