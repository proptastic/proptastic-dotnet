using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace Proptastic.Cover.Tests;

/// <summary>
/// <c>proptastic-cover threads</c>: plain code given switch points, where the tests take steps on
/// threads, each way .NET shares state rewritten, every method still compiling; elsewhere
/// nothing changed.
/// </summary>
[Collection(CoverTests.TakesConsole)]
public class SwitchingTests
{
    private static string Sample(string name) =>
        typeof(SwitchingTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(said => said.Key == name).Value!;

    /// <summary>A folder of its own holding <paramref name="name"/>, its PDB and Proptastic.Sync: a build's output folder.</summary>
    private static string Build(string name)
    {
        var folder = Path.Combine(Path.GetTempPath(), "proptastic-threads-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.Copy(Sample(name), Path.Combine(folder, name + ".dll"));
        File.Copy(Path.ChangeExtension(Sample(name), ".pdb"), Path.Combine(folder, name + ".pdb"));
        File.Copy(typeof(Proptastic.Sync.Points).Assembly.Location, Path.Combine(folder, "Proptastic.Sync.dll"));
        return folder;
    }

    /// <summary>What each method of the rewritten sample calls, as <c>Type::Method</c>.</summary>
    private static Dictionary<string, List<string>> Calls(string folder)
    {
        using var module = ModuleDefinition.ReadModule(Path.Combine(folder, "SwitchedSample.dll"));
        return module.GetType("SwitchedSample.Ledger").Methods.Where(method => method.HasBody).ToDictionary(
            method => method.Name,
            method => method.Body.Instructions.Where(instruction => instruction.OpCode.Code is Code.Call or Code.Callvirt or Code.Newobj)
                .Select(instruction => (MethodReference)instruction.Operand)
                .Select(called => $"{called.DeclaringType.GetElementType().Name}::{called.Name}")
                .ToList());
    }

    [Fact]
    public void Each_way_plain_code_shares_state_is_rewritten_and_still_compiles()
    {
        var folder = Build("SwitchedSample");
        var switched = Assert.Single(Switching.Rewrite(folder, "SwitchedSample"));
        Assert.True(switched.Probes >= 20, $"{switched.Probes} places");
        Assert.Empty(Jit.Failures(folder, ["SwitchedSample"]));
        var calls = Calls(folder);
        LocksAndWaitsAreSwitched(calls);
        SpawnsAreSwitched(calls);
        using var module = ModuleDefinition.ReadModule(Path.Combine(folder, "SwitchedSample.dll"));
        Assert.Single(module.Assembly.CustomAttributes, attribute => attribute.AttributeType.Name == "SwitchPointsAttribute");
        var configured = module.GetTypes().Single(type => type.Name.StartsWith("<Configured>", StringComparison.Ordinal));
        var awaits = configured.Methods.Single(method => method.Name == "MoveNext").Body.Instructions
            .Where(instruction => instruction.Operand is MethodReference { Name: "ConfigureAwait" } called && called.DeclaringType.Name == "Points");
        Assert.Equal(2, awaits.Count());
    }

    /// <summary>Each lock, interlocked and volatile access, wait and nap of the sample, in <paramref name="calls"/>, is a point.</summary>
    private static void LocksAndWaitsAreSwitched(Dictionary<string, List<string>> calls)
    {
        Assert.Contains("Points::MonitorEnter", calls["Locked"]);
        Assert.Contains("Points::MonitorExit", calls["Locked"]);
        Assert.DoesNotContain("Monitor::Enter", calls["Locked"]);
        Assert.Contains("Points::EnterScope", calls["Guarded"]);
        Assert.Contains("Points::ExitScope", calls["Guarded"]);
        Assert.Equal(["Points::LockEnter", "Points::LockExit"], calls["Entered"].Where(call => call.StartsWith("Points", StringComparison.Ordinal) && call != "Points::Point"));
        Assert.Equal(["Points::Point", "Interlocked::Increment"], calls["Interlocked"]);
        // four at the volatile reads and writes, one at the plain read of count
        Assert.Equal(5, calls["Volatiles"].Count(call => call == "Points::Point"));
        Assert.Contains("Points::MonitorWait", calls["Waits"]);
        Assert.Contains("Points::MonitorPulseAll", calls["Waits"]);
        Assert.Equal(["Points::Sleep"], calls["Naps"]);
    }

    /// <summary>Each way the sample spawns and joins work, in <paramref name="calls"/>, is a point, and a call outside them says so.</summary>
    private static void SpawnsAreSwitched(Dictionary<string, List<string>> calls)
    {
        Assert.Contains("Points::SemaphoreWait", calls.Single(method => method.Key.StartsWith("<Spawns>", StringComparison.Ordinal)).Value);
        Assert.Contains("Points::TaskRun", calls["Spawns"]);
        Assert.Equal(
            ["Points::NewThread", "Points::ThreadStart", "Points::ThreadJoin", "Points::QueueUserWorkItem", "Points::ParallelFor", "Points::TaskRun", "Points::TaskResult"],
            calls["Joins"].Where(call => call.StartsWith("Points", StringComparison.Ordinal)));
        Assert.Contains("Points::Unswitched", calls["Outside"]);
    }

    [Fact]
    public void A_point_is_named_for_what_it_does_and_where()
    {
        var folder = Build("SwitchedSample");
        Switching.Rewrite(folder, "SwitchedSample");
        using var module = ModuleDefinition.ReadModule(Path.Combine(folder, "SwitchedSample.dll"));
        var said = module.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions).Where(instruction => instruction.OpCode == OpCodes.Ldstr)
            .Select(instruction => (string)instruction.Operand).ToList();
        Assert.Contains(said, text => text.StartsWith("increments at Ledger.cs:", StringComparison.Ordinal));
        Assert.Contains(said, text => text.StartsWith("reads at Ledger.cs:", StringComparison.Ordinal));
        Assert.Contains("writes Ledger.flag", said);
        Assert.Contains(said, text => text.StartsWith("sleeps at Ledger.cs:", StringComparison.Ordinal));
        Assert.Contains(said, text => text.StartsWith("Parallel.For at Ledger.cs:", StringComparison.Ordinal));
    }

    [Fact]
    public void The_code_under_test_gets_a_point_at_each_field_threads_may_share()
    {
        var folder = Build("SwitchedSample");
        var file = Path.Combine(folder, "SwitchedSample.dll");
        using var library = ModuleDefinition.ReadModule(Path.Combine(folder, "Proptastic.Sync.dll"));
        using (var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true, ReadSymbols = true }))
        {
            new SwitchPoints(library).Rewrite(module, underTest: true);
            module.Write(file, new WriterParameters { WriteSymbols = true });
        }
        Assert.Empty(Jit.Failures(folder, ["SwitchedSample"]));
        using var rewritten = ModuleDefinition.ReadModule(file);
        var said = rewritten.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions).Where(instruction => instruction.OpCode == OpCodes.Ldstr)
            .Select(instruction => (string)instruction.Operand).ToList();
        Assert.Contains(said, text => text.StartsWith("reads Ledger.count at Ledger.cs:", StringComparison.Ordinal));
        Assert.Contains(said, text => text.StartsWith("writes Ledger.count at Ledger.cs:", StringComparison.Ordinal));
        Assert.DoesNotContain(said, text => text.StartsWith("reads Ledger.gate", StringComparison.Ordinal));
        Assert.DoesNotContain(said, text => text.Contains("__state", StringComparison.Ordinal) || text.Contains("<>", StringComparison.Ordinal));
    }

    [Fact]
    public void The_tests_own_classes_get_a_point_at_each_field_but_those_that_call_proptastic()
    {
        var folder = Build("SwitchedSample");
        Switching.Rewrite(folder, "SwitchedSample");
        using var rewritten = ModuleDefinition.ReadModule(Path.Combine(folder, "SwitchedSample.dll"));
        var said = rewritten.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions).Where(instruction => instruction.OpCode == OpCodes.Ldstr)
            .Select(instruction => (string)instruction.Operand).ToList();
        Assert.Contains(said, text => text.StartsWith("writes Ledger.count at Ledger.cs:", StringComparison.Ordinal));
        Assert.DoesNotContain(said, text => text.Contains("LedgerTests.runs", StringComparison.Ordinal));
    }

    [Fact]
    public void An_fsharp_ref_cell_in_the_code_under_test_gets_a_point_at_each_read_and_write()
    {
        var folder = Build("RefCellSample");
        File.Copy(Path.Combine(Path.GetDirectoryName(Sample("RefCellSample"))!, "FSharp.Core.dll"), Path.Combine(folder, "FSharp.Core.dll"));
        var file = Path.Combine(folder, "RefCellSample.dll");
        using var library = ModuleDefinition.ReadModule(Path.Combine(folder, "Proptastic.Sync.dll"));
        using (var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true, ReadSymbols = true }))
        {
            new SwitchPoints(library).Rewrite(module, underTest: true);
            module.Write(file, new WriterParameters { WriteSymbols = true });
        }
        Assert.Empty(Jit.Failures(folder, ["RefCellSample"]));
        using var rewritten = ModuleDefinition.ReadModule(file);
        foreach (var counter in new[] { "byValue", "byContents", "byOperators", "byIncr" })
        {
            var next = rewritten.GetType("RefCellSample.Counters").Methods.Single(method => method.Name == counter);
            var said = next.Body.Instructions.Where(instruction => instruction.OpCode == OpCodes.Ldstr).Select(instruction => (string)instruction.Operand);
            Assert.Equal(
                ["reads", "writes"],
                said.Select(text => Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "^(?<verb>reads|writes) count at Counters.fs:[0-9]+$")).Groups["verb"].Value).Take(2));
        }
    }

    [Fact]
    public void Tests_that_take_no_steps_on_threads_are_left_as_they_were()
    {
        var folder = Build("CoveredSample");
        var before = File.ReadAllBytes(Path.Combine(folder, "CoveredSample.dll"));
        Assert.Empty(Switching.Rewrite(folder, "CoveredSample"));
        Assert.Equal(before, File.ReadAllBytes(Path.Combine(folder, "CoveredSample.dll")));
    }

    [Theory]
    [InlineData("Proptastic", true)]
    [InlineData("Proptastic.FSharp", true)]
    [InlineData("Proptastic.Elsewhere", false)]
    public void Tests_that_hold_steps_on_threads_in_either_language_are_seen(string space, bool threaded)
    {
        var file = Path.Combine(Path.GetTempPath(), "proptastic-threaded-" + Guid.NewGuid().ToString("N") + ".dll");
        using (var module = ModuleDefinition.CreateModule("HoldsThreads", ModuleKind.Dll))
        {
            var package = new AssemblyNameReference(space, new Version(1, 0, 0, 0));
            module.AssemblyReferences.Add(package);
            var property = new TypeReference(space, "ThreadedProperty`1", module, package);
            var holder = new TypeDefinition("Tests", "Holder", Mono.Cecil.TypeAttributes.Public | Mono.Cecil.TypeAttributes.Class, module.TypeSystem.Object);
            holder.Fields.Add(new FieldDefinition("held", Mono.Cecil.FieldAttributes.Public, property));
            module.Types.Add(holder);
            module.Write(file);
        }
        Assert.Equal(threaded, Switching.Threaded(file));
    }

    [Fact]
    public void A_rewritten_assembly_is_left_as_it_is()
    {
        var folder = Build("SwitchedSample");
        Switching.Rewrite(folder, "SwitchedSample");
        Assert.Equal(0, Assert.Single(Switching.Rewrite(folder, "SwitchedSample")).Probes);
    }

    [Fact]
    public void The_tool_says_what_it_switched_or_why_it_couldnt()
    {
        var folder = Build("SwitchedSample");
        var (code, said, refused) = CoverTests.Run(["threads", folder, "SwitchedSample"]);
        Assert.Equal(0, code);
        Assert.StartsWith("switched\tSwitchedSample\t", said, StringComparison.Ordinal);
        Assert.Equal("", refused);
        (code, _, refused) = CoverTests.Run(["threads", folder]);
        Assert.Equal(1, code);
        Assert.StartsWith("proptastic-cover: name the build's folder and its test assembly: proptastic-cover threads", refused, StringComparison.Ordinal);
        var without = Build("SwitchedSample");
        File.Delete(Path.Combine(without, "Proptastic.Sync.dll"));
        (code, _, refused) = CoverTests.Run(["threads", without, "SwitchedSample"]);
        Assert.Equal(1, code);
        Assert.Contains("has no Proptastic.Sync.dll", refused, StringComparison.Ordinal);
    }
}
