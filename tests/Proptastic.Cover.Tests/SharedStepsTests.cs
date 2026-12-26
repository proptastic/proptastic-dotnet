using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil.Cil;
using Xunit;

namespace Proptastic.Cover.Tests;

/// <summary>PT0014 read from a compiled F# assembly, as an F# build gets it: each step that writes state every run shares, at the write.</summary>
public class SharedStepsTests
{
    private static string Sample =>
        typeof(SharedStepsTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(said => said.Key == "SharedSample").Value!;

    [Fact]
    public void Each_step_that_writes_state_every_run_shares_is_found_at_its_write_and_no_other()
    {
        var found = SharedSteps.Writes(Sample);
        Assert.Equal(
            [
                "Shared.fs:19 taken, a ref cell it captures [SharedSample.Shared.capturedCell]",
                "Shared.fs:26 total, a mutable of the test module [SharedSample.Shared.moduleMutable]",
                "Shared.fs:36 seen, a field of the test class [SharedSample.Shared.Tests.Steps]",
                "Shared.fs:37 runs, a static mutable of the test class [SharedSample.Shared.Tests.Steps]",
            ],
            found.Select(write => $"{Path.GetFileName(write.Place?.Document.Url)}:{write.Place?.StartLine} {write.Name}, {write.Kind} [{write.Adder}]").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_write_is_said_as_the_build_s_warning_or_error()
    {
        var write = new SharedWrite("total", "a mutable of the test module", "Tests.counts", new SequencePoint(Instruction.Create(OpCodes.Nop), new Document("/src/Tests.fs"))
        {
            StartLine = 12,
            StartColumn = 9,
            EndLine = 12,
            EndColumn = 30,
        });
        Assert.Equal(
            "/src/Tests.fs(12,9): warning PT0014: this step writes total, a mutable of the test module, which every run shares and no "
                + "schedule resets: keep it in the state steps (fun () -> …) makes [Tests.counts]",
            SharedSteps.Said(write));
        Assert.StartsWith("/src/Tests.fs(12,9): error PT0014: ", SharedSteps.Said(write, error: true), StringComparison.Ordinal);
        Assert.StartsWith("warning PT0014: ", SharedSteps.Said(write with { Place = null }), StringComparison.Ordinal);
    }
}
