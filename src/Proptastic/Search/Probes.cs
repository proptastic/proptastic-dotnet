using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace Proptastic.Search;

/// <summary>
/// The coverage map code rewritten for <c>fuzz</c> counts into (decision 66): <c>Hit(id)</c> at
/// each probe the rewriter added, at a method's entry and at each place control can jump to. A
/// pair of probes in a row, an edge, is one of 65,536 counters, its place the two ids mixed; a
/// counter saturates rather than wraps, so a count's bucket stays true. Each probe passed is also
/// marked, so a search says how many of the probes loaded it reached: there are more edges than
/// probes, so edges can't be counted against them. Off a search the counts
/// are kept and never read. Only code rewritten for coverage calls it: it isn't the API, and may
/// change in any release.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class Probes
{
    /// <summary>How many counters there are.</summary>
    internal const int Size = 1 << 16;

    private static readonly byte[] Counts = new byte[Size];

    private static readonly bool[] Passed = new bool[Size];

    [ThreadStatic]
    private static int previous;

    /// <summary>A probe passed: counts the edge from the last probe to this one.</summary>
    public static void Hit(int id)
    {
        var edge = (id ^ previous) & (Size - 1);
        if (Counts[edge] != byte.MaxValue)
        {
            Counts[edge]++;
        }
        Passed[id & (Size - 1)] = true;
        previous = (int)((uint)id >> 1);
    }

    /// <summary>Forgets every count, before an input runs.</summary>
    internal static void Clear()
    {
        Array.Clear(Counts);
        Array.Clear(Passed);
        previous = 0;
    }

    /// <summary>The counts since the last <see cref="Clear"/>, read in place.</summary>
    internal static ReadOnlySpan<byte> Live => Counts;

    /// <summary>The probes passed since the last <see cref="Clear"/>, each by its id's place, read in place.</summary>
    internal static ReadOnlySpan<bool> Reached => Passed;

    /// <summary>
    /// How many probes the code a test assembly runs has: the sum of the
    /// <see cref="ProbedAttribute"/> of <paramref name="tests"/> and each assembly it references,
    /// and theirs in turn, loaded now, as .NET loads an assembly only once it's called; the
    /// platform's own assemblies are left out, as no rewriter touches them. None where nothing was
    /// rewritten.
    /// </summary>
    internal static long Loaded(Assembly tests)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var waiting = new Stack<Assembly>([tests]);
        long probes = 0;
        while (waiting.TryPop(out var assembly))
        {
            if (!seen.Add(assembly.FullName ?? ""))
            {
                continue;
            }
            probes += assembly.GetCustomAttribute<ProbedAttribute>()?.Probes ?? 0;
            foreach (var name in assembly.GetReferencedAssemblies().Where(name => !Platform(name.Name)))
            {
                if (Load(name) is { } referenced)
                {
                    waiting.Push(referenced);
                }
            }
        }
        return probes;
    }

    /// <summary>Whether the assembly named <paramref name="name"/> is the platform's own.</summary>
    private static bool Platform(string? name) =>
        name is null or "mscorlib" or "netstandard"
        || name.StartsWith("System", StringComparison.Ordinal)
        || name.StartsWith("Microsoft", StringComparison.Ordinal);

    /// <summary>The assembly <paramref name="name"/> names, loaded; null where it can't be.</summary>
    private static Assembly? Load(AssemblyName name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (Exception unloadable) when (unloadable is System.IO.FileNotFoundException or System.IO.FileLoadException or BadImageFormatException)
        {
            return null;
        }
    }
}

/// <summary>
/// How many probes the rewriter added to an assembly, so a search counts branches reached over
/// branches loaded, never as a share of code it hasn't loaded. Only the rewriter puts it on an
/// assembly.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ProbedAttribute(int probes) : Attribute
{
    /// <summary>The probes the rewriter added.</summary>
    public int Probes => probes;
}
