using System;

namespace Proptastic.Bench;

/// <summary>One property timed: whether it fails, and whether it's timed only with
/// <c>--slow</c>.</summary>
public sealed record Scenario(string Name, bool Fails, bool Slow, Action Check)
{
    /// <summary>A property that passes.</summary>
    public static Scenario Passes(string name, Action check) => new(name, Fails: false, Slow: false, check);

    /// <summary>A property that fails, timed to the end of shrinking and the report.</summary>
    public static Scenario FailsOn(string name, Action check) => new(name, Fails: true, Slow: false, check);
}
