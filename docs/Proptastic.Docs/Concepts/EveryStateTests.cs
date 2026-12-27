// Every state: a stateful test of a small model visits each state once in place of random runs,
// two traffic lights at a crossing, one that turns green too soon, and a state that leaves the
// other light out.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

// snippet: every-state-crossing
public enum Light { Red, Green, Amber }

// Two lights at a crossing, each stepping red, green, amber.
public class Crossing
{
    public Light North { get; private set; } = Light.Red;

    public Light East { get; private set; } = Light.Red;

    public void ChangeNorth() => North = Changed(North, East);

    public void ChangeEast() => East = Changed(East, North);

    // What a light steps to: green has to wait for the other's red.
    protected virtual Light Changed(Light light, Light other) => light switch
    {
        Light.Red => other == Light.Red ? Light.Green : Light.Red,
        Light.Green => Light.Amber,
        _ => Light.Red,
    };

    public bool OneIsRed => North == Light.Red || East == Light.Red;
}
// end snippet

/// <summary>One that goes green as soon as the other isn't.</summary>
public class HastyCrossing : Crossing
{
    protected override Light Changed(Light light, Light other) =>
        light == Light.Red && other != Light.Green ? Light.Green : base.Changed(light, other);
}

public class EveryStateTests
{
    // snippet: every-state-passes
    [Fact]
    public void OneLightIsAlwaysRed()
    {
        ForAll(Steps(() => new Crossing())
                .Step("north", crossing => crossing.ChangeNorth())
                .Step("east", crossing => crossing.ChangeEast())
                .Invariant("one light is red", crossing => crossing.OneIsRed))
            .InEveryState(crossing => (crossing.North, crossing.East))
            .Check();
    }
    // end snippet

    // snippet: every-state-hasty
    [Fact, FailsOnPurpose("every-state")]
    public void OneHastyLightIsAlwaysRed()
    {
        ForAll(Steps<Crossing>(() => new HastyCrossing())
                .Step("north", crossing => crossing.ChangeNorth())
                .Step("east", crossing => crossing.ChangeEast())
                .Invariant("one light is red", crossing => crossing.OneIsRed))
            .InEveryState(crossing => (crossing.North, crossing.East))
            .Check();
    }
    // end snippet

    // snippet: every-state-left-out
    [Fact, FailsOnPurpose("every-state")]
    public void OneLightIsAlwaysRedByTheNorthAlone()
    {
        ForAll(Steps(() => new Crossing())
                .Step("north", crossing => crossing.ChangeNorth())
                .Step("east", crossing => crossing.ChangeEast())
                .Invariant("one light is red", crossing => crossing.OneIsRed))
            .InEveryState(crossing => crossing.North)
            .Check();
    }
    // end snippet
}

public class EveryStatePageTests
{
    private const string Test = "Concepts.EveryStateTests.";

    [Fact]
    public void The_failures_are_the_every_state_pages() =>
        Failing.Capture(
            "every-state",
            new Failing("hasty", Test + "OneHastyLightIsAlwaysRed") { Coloured = true },
            new Failing("left-out", Test + "OneLightIsAlwaysRedByTheNorthAlone") { Coloured = true });

    [Fact]
    public void The_pass_is_the_every_state_pages() =>
        Passing.Capture(
            "every-state-passes",
            new Failing("crossing", Test + "OneLightIsAlwaysRed"));
}
