// The F# a page shows beside the C#, for the guides on deadlocks, races in plain code, recursive
// values and following a model, a spec or a Lean model: each property that fails or passes on
// purpose run alone and captured as the C#'s is, under `docs/output/fsharp/<page>/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class ModelsTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    [Fact]
    public void The_failure_is_the_deadlock_pages() =>
        Failing.Capture(
            "fsharp/deadlock",
            new Failing("inherited", "Deadlock.DeadlockTests.the inherited desk never deadlocks") { Project = Project });

    [Fact]
    public void The_pass_is_the_deadlock_pages() =>
        Passing.Capture(
            "fsharp/deadlock-passes",
            new Failing("fixed", "Deadlock.DeadlockTests.the fix never deadlocks") { Project = Project });

    [Fact]
    public void The_failures_are_the_races_pages() =>
        Failing.Capture(
            "fsharp/races",
            new Failing("lost-update", "Races.RacesTests.a lost update is found") { Project = Project },
            new Failing("deadlock", "Races.RacesTests.a deadlock through locks names the fields") { Project = Project });

    [Fact]
    public void The_failures_are_the_recursive_pages() =>
        Failing.Capture(
            "fsharp/recursive",
            new Failing("reads-back", "Nested.ExpressionsTests.what is printed reads back") { Project = Project },
            new Failing("only-that-key", "Nested.SearchTreeTests.removing a key keeps the others") { Project = Project });

    [Fact]
    public void The_failure_is_the_follows_pages() =>
        Failing.Capture(
            "fsharp/follows",
            new Failing("the-desk", "DeskOrders.DeskFollowsTheModelTests.the desk follows the model") { Project = Project });

    [Fact]
    public void The_pass_is_the_follows_pages() =>
        Passing.Capture(
            "fsharp/follows-passes",
            new Failing("small-orders", "DeskOrders.DeskFollowsTheModelTests.small orders all fit") { Project = Project });

    [Fact]
    [NeedsLean]
    public void The_lean_pass_is_the_counter_lean_pages() =>
        Passing.Capture(
            "fsharp/counter-lean-passes",
            new Failing("fixed", "Following.CounterLeanTests.the fixed counter follows its Lean model") { Project = Project });

    [Fact]
    public void The_spec_passes_are_the_counter_spec_pages()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Passing.Capture(
            "fsharp/counter-spec-passes",
            new Failing("fixed", "Following.CounterSpecTests.the fixed counter follows its spec") { Project = Project, Under = Tlc.Setting() },
            new Failing("past-the-graph", "Following.CounterSpecTests.the fixed counter follows its spec past the graph") { Project = Project, Under = Tlc.Setting() });
    }
}
