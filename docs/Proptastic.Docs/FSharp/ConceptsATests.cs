// The F# twins of the concepts pages' captures: classify and require, domains and choices, every
// value, every state, fuzzing, health checks and targeted tries, each run alone and captured as
// the C#'s are, under `docs/output/fsharp/<page>/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class ConceptsATests
{
    private const string Project = "Proptastic.Docs.FSharp";

    [Fact]
    public void The_failures_are_the_classify_pages() =>
        Failing.Capture(
            "fsharp/classify",
            new Failing("full-baskets", "Concepts.ClassifyTests.full baskets come up") { Project = Project });

    [Fact]
    public void The_passes_are_the_classify_pages() =>
        Passing.Capture(
            "fsharp/classify-passes",
            new Failing("eighteen", "Concepts.ClassifyTests.baskets of eighteen come up") { Project = Project });

    [Fact]
    public void The_failure_is_the_choices_pages() =>
        Failing.Capture(
            "fsharp/choices",
            new Failing("digits", "Concepts.ChoicesTests.digits add up to under ten") { Project = Project });

    [Fact]
    public void The_choices_shown_are_what_a_run_saves()
    {
        var file = "";
        var saved = "";
        Child.Run(
            new Failing("choices", "Concepts.ChoicesTests.digits add up to under ten") { Project = Project },
            folder =>
            {
                file = Assert.Single(Directory.GetFiles(Path.Combine(folder, "counterexamples")));
                saved = File.ReadAllText(file);
            });
        Assert.StartsWith("Concepts.ChoicesTests_digits_add_up_to_under_ten-", Path.GetFileName(file), StringComparison.Ordinal);
        DocsFolder.Hold(
            Path.Combine(DocsFolder.Output, "fsharp", "choices-files", "choices.txt"), saved, "output/fsharp/choices-files/choices.txt");
    }

    [Fact]
    public void The_failures_are_the_every_value_pages() =>
        Failing.Capture(
            "fsharp/every-value",
            new Failing("waived", "Concepts.EveryValueTests.an urgent buy of up to two lots is free") { Project = Project },
            new Failing("too-many", "Concepts.EveryValueTests.a fee is never more than a lot for any count") { Project = Project });

    [Fact]
    public void The_passes_are_the_every_value_pages() =>
        Passing.Capture(
            "fsharp/every-value-passes",
            new Failing("fee", "Concepts.EveryValueTests.a fee is never more than a lot each") { Project = Project },
            new Failing("hint", "Concepts.EveryValueTests.a fee is never more than a lot") { Project = Project });

    [Fact]
    public void The_failures_are_the_every_state_pages() =>
        Failing.Capture(
            "fsharp/every-state",
            new Failing("hasty", "Concepts.EveryStateTests.one hasty light is always red") { Project = Project, Coloured = true },
            new Failing("left-out", "Concepts.EveryStateTests.one light is always red by the north alone") { Project = Project, Coloured = true });

    [Fact]
    public void The_pass_is_the_every_state_pages() =>
        Passing.Capture(
            "fsharp/every-state-passes",
            new Failing("crossing", "Concepts.EveryStateTests.one light is always red") { Project = Project });

    [Fact]
    public void The_failure_is_the_fuzzing_pages() =>
        Failing.Capture(
            "fsharp/fuzzing",
            new Failing("headers", "Concepts.FuzzingTests.any header reads or none", Seed: "0x1") { Project = Project });

    [Fact]
    public void The_warnings_are_the_health_checks_pages() =>
        Passing.Capture(
            "fsharp/health-checks",
            new Failing("slow", "Concepts.HealthChecksTests.a credential matches its password") { Project = Project },
            new Failing("nondeterministic", "Concepts.HealthChecksTests.an order is priced below its total") { Project = Project });

    [Fact]
    public void The_failure_is_the_targeted_tries_pages() =>
        Failing.Capture(
            "fsharp/targeted",
            new Failing("totals", "Concepts.TargetedTests.delivery is free for every basket", "0xf") { Project = Project });
}
