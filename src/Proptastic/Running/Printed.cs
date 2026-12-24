using System;
using System.IO;
using System.Threading;

namespace Proptastic.Running;

/// <summary>
/// Where what a run prints beside its failure goes: the console's out and error, or, in a scope,
/// writers of the code's own, so a test reads what its property printed without taking the
/// console from the tests running beside it.
/// </summary>
internal static class Printed
{
    private static readonly AsyncLocal<(TextWriter Out, TextWriter Error)?> Scoped = new();

    /// <summary>Where a pass's lines go: its statistics.</summary>
    internal static TextWriter Out => Scoped.Value?.Out ?? Console.Out;

    /// <summary>Where a run's warnings go: a budget that ran out.</summary>
    internal static TextWriter Error => Scoped.Value?.Error ?? Console.Error;

    /// <summary>Prints to <paramref name="out"/> and <paramref name="error"/> in what follows, until disposed.</summary>
    internal static IDisposable To(TextWriter @out, TextWriter error)
    {
        var outer = Scoped.Value;
        Scoped.Value = (@out, error);
        return new Restore(() => Scoped.Value = outer);
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
