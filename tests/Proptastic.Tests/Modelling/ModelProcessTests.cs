using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Proptastic.Modelling;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Modelling;

/// <summary>A command model as a process of its own: started, asked a line at a time, and stopped once the property is done.</summary>
public class ModelProcessTests
{
    /// <summary>The leap-year model this repository builds, <c>tests/LeapModel</c>.</summary>
    private static string Leap =>
        typeof(ModelProcessTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(said => said.Key == "LeapModel").Value!;

    private static string Folder => Path.GetDirectoryName(Path.GetFullPath(Leap))!;

    [Fact]
    public void A_command_model_is_followed_and_stopped()
    {
        using var @out = new StringWriter();
        using (Printed.To(@out, TextWriter.Null))
        {
            ForAll(Integers().AtLeast(1).AtMost(3_000)).Seed(0x5eed).Follows(Command("dotnet", Leap), year => DateTime.IsLeapYear(year));
        }
        Assert.StartsWith("followed model Leap on 100 tries (command) · outcomes leap ", @out.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void An_answer_the_model_doesnt_give_fails_leading_with_the_verdict()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().AtLeast(1).AtMost(3_000)).Seed(0x5eed).Follows(Command("dotnet", Leap), year => year % 4 == 0, "EveryFourth")).Message;
        Assert.StartsWith("does not follow model Leap (command)\nmodel Leap said false, code said true (outcome common)\n\nEveryFourth failed after ", failure, StringComparison.Ordinal);
        Assert.Contains("  shrunk counterexample: year = 100\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_model_that_stops_is_said_to_have_stopped()
    {
        var session = Starting.Started(Command("dotnet", Leap), Folder, Folder);
        Assert.Throws<ModelFailure>(() => session.Ask(new ModelJson.Arr([new ModelJson.Str("stop")])));
        Assert.Null(session.Close());
    }

    [Fact]
    public void A_program_that_isnt_there_fails_saying_so()
    {
        var missing = Assert.Throws<ModelFailure>(() => Starting.Started(Command("models/missing"), Folder, Folder));
        Assert.Equal("proptastic: couldn't start the model models/missing (no such program)", missing.Message);
        var unnamed = Assert.Throws<ModelFailure>(() => Starting.Started(Command("no-such-model-anywhere"), Folder, Folder));
        Assert.Equal("proptastic: couldn't start the model no-such-model-anywhere (no no-such-model-anywhere on the PATH)", unnamed.Message);
    }

    [Fact]
    public void A_lean_model_that_isnt_built_says_how_to_build_it()
    {
        var project = Path.Combine(Folder, "models", "lean");
        var unbuilt = Assert.Throws<ModelFailure>(() => Starting.Started(Lean("TradingDesk"), Folder, Path.Combine(Folder, "models")));
        Assert.EndsWith($": run `lake build` in {project}", unbuilt.Message, StringComparison.Ordinal);
        Assert.Equal(new UnstartedLean("TradingDesk", Path.Combine(project, ".lake", "build", "bin", "trading-desk" + (OperatingSystem.IsWindows() ? ".exe" : "")), project), unbuilt.Unstarted);
    }
}
