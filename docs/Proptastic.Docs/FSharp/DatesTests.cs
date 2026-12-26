// The F# twins of the dates, formats and language-types guides' failures, each run alone and
// captured as the C#'s are, under `docs/output/fsharp/<page>/`. The formats guide's base64 and
// paths failures are FSharpTests' captures, exported under these pages' names too (ExportTests).
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class DatesTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    [Fact]
    public void The_failures_are_the_dates_pages() =>
        Failing.Capture(
            "fsharp/dates",
            new("a-year-on", "Desk.DateFailures.a certificate is valid for a year") { Project = Project },
            new("plus-months", "Desk.DateFailures.a month on and back is the same day") { Project = Project },
            new("there-and-back", "Desk.DateFailures.stepping there and back returns") { Project = Project },
            new("clock-backwards", "Desk.DateFailures.a run never takes less than nothing") { Project = Project },
            // 0x1: draws are keyed on the test's name, and 0x5eed's run finds another zone's gap first
            new("an-hour-later", "Desk.DateFailures.a reminder comes an hour after the start", "0x1") { Project = Project },
            new("serial-nanoseconds", "Desk.DateFailures.a cell's date round-trips to the tick") { Project = Project },
            new("importing-cells", "Desk.DateFailures.an imported cell exports as it was") { Project = Project });

    [Fact]
    public void The_failures_are_the_formats_pages() =>
        Failing.Capture(
            "fsharp/formats",
            new Failing("numerals-quantity", "Formats.FormatsTests.a quantity reads as it was typed") { Project = Project });

    [Fact]
    public void The_failure_is_the_language_types_pages() =>
        Failing.Capture(
            "fsharp/language-types",
            new Failing("unsigned-past", "Types.LanguageTypesTests.a larger counter is past") { Project = Project });
}
