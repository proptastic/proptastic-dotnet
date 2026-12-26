using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Proptastic.Cover.Tests;

/// <summary>
/// PT0013 read from a compiled assembly, as an F# build gets it: each test that returns a property
/// never checked, or a Task, ValueTask or Async of one, at the line its body starts; and nothing
/// for a property kept, shared or checked elsewhere.
/// </summary>
public class UncheckedTests
{
    private static List<UncheckedTest> Found() =>
        [.. Unchecked.Tests(typeof(UncheckedTests).Assembly.Location)
            .Where(test => test.Test.StartsWith("Proptastic.Cover.Tests.Samples.", StringComparison.Ordinal))
            .OrderBy(test => test.Line)];

    [Fact]
    public void Each_test_returning_a_property_is_found_at_its_line()
    {
        Assert.Equal(
            [
                "Returned.Fact Property 12",
                "Returned.Derived Property 15",
                "Returned.Stateful StatefulProperty 18",
                "Returned.Awaited Property 21",
                "Returned.Valued Property 24",
                "Returned.Async Property 27",
                "Returned.FSharp Property 30",
                "Returned.FSharpStateful StatefulProperty 33",
                "Returned.FSharpThreaded ThreadedProperty 36",
            ],
            Found().Select(test => $"{test.Test["Proptastic.Cover.Tests.Samples.".Length..]} {test.Property} {test.Line}"));
        Assert.All(Found(), test => Assert.Equal("UncheckedSamples.cs", Path.GetFileName(test.File)));
    }

    [Fact]
    public void A_test_is_said_as_the_builds_warning_or_error()
    {
        var test = new UncheckedTest("Tests.sorts", "Property", "/src/Tests.fs", 12, 5);
        Assert.Equal(
            "/src/Tests.fs(12,5): warning PT0013: this Property is returned by a test, never checked, so it runs nothing "
                + "and its test passes: end it with |> check (fun … -> …) [Tests.sorts]",
            Unchecked.Said(test));
        Assert.StartsWith("/src/Tests.fs(12,5): error PT0013: ", Unchecked.Said(test, error: true), StringComparison.Ordinal);
        Assert.StartsWith("warning PT0013: ", Unchecked.Said(test with { File = null }), StringComparison.Ordinal);
    }
}
