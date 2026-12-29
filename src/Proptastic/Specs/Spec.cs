using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Proptastic.Files;
using Proptastic.Modelling;
using Proptastic.Report;
using Proptastic.Running;
using Proptastic.Specs;
using Proptastic.Stateful;

namespace Proptastic;

/// <summary>
/// A TLA+ spec a stateful test follows, made by <see cref="Properties.Spec{TState, TVariables}"/>:
/// its name, where its graph is when it isn't where models go, what the steps' state is in the
/// spec's variables, and whether it's within the constants TLC checked.
/// </summary>
/// <typeparam name="TState">The state the steps are taken on.</typeparam>
public sealed class Spec<TState>
{
    internal Spec(string name, string? graph, Func<TState, Dictionary<string, Tla>> variables, Func<TState, bool> within) =>
        (Name, Graph, Variables, Within) = (name, graph, variables, within);

    internal string Name { get; }

    /// <summary>The graph's path from the test project's folder, when it isn't where models go.</summary>
    internal string? Graph { get; }

    internal Func<TState, Dictionary<string, Tla>> Variables { get; }

    internal Func<TState, bool> Within { get; }

    /// <summary><c>Spec(Reserve)</c>: the spec, by its name.</summary>
    public override string ToString() => $"Spec({Name})";
}

public static partial class Properties
{
    /// <summary>
    /// A TLA+ spec a stateful test follows, <c>.Follows(Spec("Reserve", (Desk desk) =&gt; new {
    /// position = desk.Position }, desk =&gt; desk.Position &lt;= 100))</c>, by its name: its state
    /// graph is the one TLC dumped beside it, <c>models/tla/Reserve.dot</c> in the test project's
    /// folder (<c>PROPTASTIC_MODELS</c> moves the directory), or <paramref name="graph"/>, its path
    /// from there. <paramref name="variables"/> gives the spec's variables the state has, as an
    /// object or a dictionary of their values, written as a model's JSON writes them and compared
    /// by the spec's own values: a TLA+ set with a collection holding the same members, each once,
    /// in any order; a sequence with a list, in order; a function or a record with an object, its
    /// keys compared as their text; a number with a whole number; a string, or a model value the
    /// config declares, with a string; <c>TRUE</c> and <c>FALSE</c> with booleans; and an
    /// <see cref="ITlaValue"/> as it says. A step's arguments are compared with its <c>last</c>
    /// each only with its own kind, so <c>"1"</c> is never <c>1</c>. <paramref name="within"/> says
    /// whether the state is within the constants TLC checked the spec with: a step to one that
    /// isn't left the model, and the rest of its run is counted, not checked.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class Desk
    /// {
    ///     public int Position { get; set; }
    /// }
    ///
    /// var reserve = Spec("Reserve",
    ///     (Desk desk) => new { position = desk.Position },
    ///     desk => desk.Position &lt;= 100);
    /// Assert.Equal("Spec(Reserve)", reserve.ToString());
    /// // ForAll(steps).Follows(reserve) runs the steps on TLC's graph, models/tla/Reserve.dot.
    /// </code>
    /// </example>
    public static Spec<TState> Spec<TState, TVariables>(string name, Func<TState, TVariables> variables, Func<TState, bool> within, string? graph = null)
    {
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(within);
        return new(name, graph, state => TlaJson.State(variables(state)), within);
    }
}

public sealed partial record StatefulProperty<TState>
{
    private ImmutableList<Unreachable> unreachable = [];

    /// <summary>
    /// Says an action of the spec the steps follow can't come up, and why:
    /// <c>.Unreachable("Expire", "no clock here")</c>. A pass prints the reason, and the run fails
    /// if the action comes up after all.
    /// </summary>
    public StatefulProperty<TState> Unreachable(string action, string reason) => this with { unreachable = unreachable.Add(new(action, reason)) };

    /// <summary>
    /// Runs the steps following <paramref name="spec"/>, in place of <c>Check</c>: after every
    /// step, the step taken must reach a state the spec's step for that action and those arguments
    /// reaches, and a step that changes nothing passes only where the spec has no such step. A run
    /// that doesn't follow it fails, shrinking as any failure does, <c>step N is not one spec
    /// &lt;name&gt; allows: &lt;step&gt;</c>, then what the spec allowed, what the code did, and
    /// what differs. A pass fails too when an action of the spec never came up and
    /// <c>.Unreachable</c> doesn't say why, or one it names came up; otherwise it prints what it
    /// followed, how often each action came up, and how sure it is.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Follows(Spec<TState> spec, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(spec);
        Followed(spec, Assembly.GetCallingAssembly(), (test, file, line));
    }

    /// <summary>Runs the steps following <paramref name="spec"/>, as <c>Follows</c> does, for the test in <paramref name="tests"/> at <paramref name="at"/>: as another language's entry points run it.</summary>
    internal void Followed(Spec<TState> spec, Assembly tests, (string Test, string File, int Line) at)
    {
        if (Refusal is { } refused)
        {
            throw new ArgumentException(Dialect.Hinted(refused));
        }
        Setting.CheckAll();
        ISpecRoute<TState> following;
        try
        {
            following = Route(spec, Projects.Of(at.File, Path.GetDirectoryName(tests.Location) ?? "") ?? Directory.GetCurrentDirectory());
        }
        catch (ModelFailure unfollowed)
        {
            throw new PropertyFailedException(unfollowed.Message, unfollowed);
        }
        var (visiting, places) = Visiting(steps with { Watching = following.Watching });
        new Run(Asked(tests, at, visiting) with { Following = following, Places = places }).Check();
    }

    /// <summary>
    /// One property's runs following <paramref name="spec"/>, the test project's folder
    /// <paramref name="root"/>: by its graph when it has one; with none, but its module and config
    /// beside where it goes, by TLC traces (decision 110). It throws a <see cref="ModelFailure"/>
    /// where it can't be followed.
    /// </summary>
    internal ISpecRoute<TState> Route(Spec<TState> spec, string root)
    {
        var file = spec.Graph is { } graph ? Path.GetFullPath(Path.Combine(root, graph)) : Path.Combine(root, Setting.Models.Said() ?? "models", "tla", spec.Name + ".dot");
        // a full path to a graph, a file, is never a root, so has a folder
        var files = new SpecFiles(spec.Name, Path.GetDirectoryName(file)!);
        var tlc = Setting.Tlc.Said() is { } jar ? Tlc.At(Path.GetFullPath(Path.Combine(root, jar))) : null;
        var invariants = new Invariants(new SpecConfig(files), tlc, Setting.Mutant.Said() is not null);
        if (!File.Exists(file) && File.Exists(files.Config) && File.Exists(files.Module))
        {
            var traced = new TracedSpec(files, File.ReadAllText(files.Module));
            SpecActions.Refuse(unreachable, spec.Name, traced.Followed.Actions);
            return new SpecTraces<TState>(spec, traced, (files.Version(file), invariants), unreachable);
        }
        var read = Graph.Read(spec.Name, file);
        SpecActions.Refuse(unreachable, spec.Name, read.Actions);
        return new SpecFollowing<TState>(spec, read, (files.Version(file), invariants), unreachable);
    }
}

/// <summary>How one property's runs follow a spec: checked as they go, by its graph, or by TLC once they ran, by TLC traces (decision 110).</summary>
internal interface ISpecRoute<TState> : IFollowed
{
    /// <summary>What watches the steps for it.</summary>
    Watching<TState> Watching { get; }
}
