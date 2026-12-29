using System.Collections.Generic;
using Proptastic.Running;

namespace Proptastic.Stateful;

/// <summary>
/// A try's steps, as drawn before any is taken, or as <c>.Example(…)</c> pins them: what a
/// stateful property's check plays on a new state. Steps that draw from what the run has done are
/// drawn as the try plays them, from the try's own source, lent to its check. It has no source
/// form of its own: a failure with no trace of its steps pins its seed.
/// </summary>
internal sealed class Script<TState>
{
    /// <summary>The most steps a try takes.</summary>
    internal const int Most = 50;

    /// <summary>How likely another step is, each time: a run is 8 steps long on average.</summary>
    internal const double Another = 7.0 / 8.0;

    internal Script(IReadOnlyList<DrawnStep<TState>> steps) => Steps = steps;

    /// <summary>
    /// The steps a try draws from <paramref name="source"/> as it plays them; <paramref name="ahead"/>
    /// where they could all be drawn before any is taken, so each draws what it would have then.
    /// </summary>
    internal Script(Source source, bool ahead = false) => (Lent, Ahead) = (source, ahead);

    internal IReadOnlyList<DrawnStep<TState>> Steps { get; } = [];

    /// <summary>The try's source, when its steps are drawn as the try plays them.</summary>
    internal Source? Lent { get; }

    /// <summary>Whether steps that could be drawn before any is taken are drawn as the try plays them.</summary>
    internal bool Ahead { get; }

    /// <summary>How many steps the play drew from the lent source.</summary>
    internal int Played { get; set; }

    /// <summary>How many steps were drawn, as a failure with no trace of them shows them: <c>3 steps</c>.</summary>
    public override string ToString() => Run.Counted(Steps.Count + Played, "step", "steps");
}

/// <summary>The steps a try draws ahead: one after another until the flag says stop, or 50 of them, each in a span holding its flag, its pick and its arguments.</summary>
internal sealed class StepsDomain<TState>(Steps<TState> steps) : Domain<Script<TState>>
{
    internal override string Shape => "Steps(…)";

    public override Script<TState> Draw(Source source) =>
        source.IsStepwise ? new Script<TState>(source, ahead: true) : All(source);

    private Script<TState> All(Source source)
    {
        var span = source.OpenRun(steps.Kinds.Count);
        try
        {
            var drawn = new List<DrawnStep<TState>>();
            while (drawn.Count < Script<TState>.Most)
            {
                var flag = source.Mark;
                if (!source.Flag(Script<TState>.Another))
                {
                    break;
                }
                var step = source.Open(Label.Step, flag);
                var kind = steps.Kinds[source.Step(steps.Kinds.Count)];
                drawn.Add(source.Stepping(steps.ByCase(kind), () => kind.Draw(source, null)));
                source.Close(step);
            }
            return new Script<TState>(drawn);
        }
        finally
        {
            source.CloseRun(span);
        }
    }
}
