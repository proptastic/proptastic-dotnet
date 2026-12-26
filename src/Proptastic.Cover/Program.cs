using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic.Cover;

/// <summary>
/// <c>proptastic-cover &lt;folder&gt; &lt;tests&gt; [assembly…]</c>: rewrites the code under test in
/// a build's output folder for fuzz's coverage, then compiles every method it rewrote. It says
/// one line for each assembly, <c>covered\t&lt;name&gt;\t&lt;probes&gt;</c>, and exits 0; or says
/// what went wrong on stderr and exits 1. Only <c>proptastic fuzz</c> runs it, on a build of its
/// own. <c>proptastic-cover threads &lt;folder&gt; &lt;tests&gt;</c> gives the tests and the code
/// under test switch points instead, saying <c>switched\t&lt;name&gt;\t&lt;places&gt;</c> for each,
/// where the tests take steps on threads: what Proptastic's targets run after every build.
/// <c>proptastic-cover unchecked &lt;assembly&gt; [error]</c> says, as the build's warnings, each
/// test there that returns a property never checked (<see cref="Unchecked"/>), as errors where
/// <c>error</c>: what the targets run after an F# build. <c>proptastic-cover shared &lt;assembly&gt;
/// [error]</c> says the same of each step that writes state every run shares (<see cref="SharedSteps"/>).
/// </summary>
internal static class Program
{
    /// <summary>Says each test in <paramref name="assembly"/> that returns a property never checked, and exits 0: a warning never stops a build by its exit.</summary>
    private static int Warned(string assembly, bool error)
    {
        try
        {
            foreach (var test in Unchecked.Tests(assembly))
            {
                Console.WriteLine(Unchecked.Said(test, error));
            }
        }
        catch (Exception failed) when (failed is System.IO.IOException or BadImageFormatException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"proptastic-cover: {failed.Message}");
        }
        return 0;
    }

    /// <summary>Says each write of state every run shares by a step in <paramref name="assembly"/>, and exits 0.</summary>
    private static int Shared(string assembly, bool error)
    {
        try
        {
            foreach (var write in SharedSteps.Writes(assembly))
            {
                Console.WriteLine(SharedSteps.Said(write, error));
            }
        }
        catch (Exception failed) when (failed is System.IO.IOException or BadImageFormatException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"proptastic-cover: {failed.Message}");
        }
        return 0;
    }

    private static int Main(string[] args)
    {
        var error = args.Length == 3 && args[2] == "error";
        return args.Length is 2 or 3 && args[0] == "unchecked" ? Warned(args[1], error)
            : args.Length is 2 or 3 && args[0] == "shared" ? Shared(args[1], error)
            : Rewritten(args);
    }

    /// <summary>Rewrites a build's output folder, for fuzz's coverage or for switch points, as <paramref name="args"/> say.</summary>
    private static int Rewritten(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("proptastic-cover: name the build's folder and its test assembly: proptastic-cover <folder> <tests> [assembly…]");
            return 1;
        }
        var threads = args[0] == "threads";
        if (threads && args.Length != 3)
        {
            Console.Error.WriteLine("proptastic-cover: name the build's folder and its test assembly: proptastic-cover threads <folder> <tests>");
            return 1;
        }
        try
        {
            var covered = threads ? Switching.Rewrite(args[1], args[2]) : Covering.Rewrite(args[0], args[1], [.. args.Skip(2)]);
            return Compiled(threads ? args[1] : args[0], covered) ? Told(covered, threads ? "switched" : "covered") : 1;
        }
        catch (Exception failed) when (failed is InvalidOperationException or System.IO.IOException or BadImageFormatException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"proptastic-cover: {failed.Message}");
            return 1;
        }
    }

    /// <summary>Whether each assembly <paramref name="covered"/> rewrote in <paramref name="folder"/> still compiles, saying which methods don't.</summary>
    private static bool Compiled(string folder, IReadOnlyList<Covered> covered)
    {
        var failures = Jit.Failures(folder, covered.Where(one => one.Probes > 0).Select(one => one.Name));
        if (failures.Count > 0)
        {
            Console.Error.WriteLine("proptastic-cover: the rewritten code wouldn't compile:\n  " + string.Join("\n  ", failures));
        }
        return failures.Count == 0;
    }

    /// <summary>Prints each assembly rewritten, <paramref name="verb"/> and its probes: 0, the exit code.</summary>
    private static int Told(IReadOnlyList<Covered> covered, string verb)
    {
        foreach (var one in covered)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{verb}\t{one.Name}\t{one.Probes}"));
        }
        return 0;
    }
}
