using System;
using System.Threading;

namespace Proptastic.Running;

/// <summary>
/// Who is told how many runs each shrink took, where proptastic's own tests measure it, as the
/// shrinking challenge's results are given: nobody unless a test listens, for what follows on its
/// own async flow. It's no part of a failure or an event.
/// </summary>
internal static class ShrinkRuns
{
    private static readonly AsyncLocal<Action<int>?> Listening = new();

    /// <summary>Tells <paramref name="told"/> each shrink's runs until the scope is disposed.</summary>
    internal static IDisposable Told(Action<int> told)
    {
        var outer = Listening.Value;
        Listening.Value = told;
        return new Restore(() => Listening.Value = outer);
    }

    /// <summary>Tells whoever listens that a shrink took <paramref name="runs"/> runs.</summary>
    internal static void Took(int runs) => Listening.Value?.Invoke(runs);

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
