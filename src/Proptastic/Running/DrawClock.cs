using System;
using System.Diagnostics;
using System.Threading;

namespace Proptastic.Running;

/// <summary>
/// What drawing one try's values took, for the health checks (decision 46): how long, and the
/// values its filters drew and rejected. The run starts one around each draw, and a filter finds
/// it through the async flow.
/// </summary>
internal sealed class DrawClock
{
    private static readonly AsyncLocal<DrawClock?> Now = new();

    private readonly long started = Stopwatch.GetTimestamp();
    private DrawClock? outer;

    /// <summary>How long drawing took, once stopped.</summary>
    internal long Ticks { get; private set; }

    /// <summary>The values the try's filters drew.</summary>
    internal long FilterDrew { get; private set; }

    /// <summary>Those of them the filters rejected.</summary>
    internal long FilterRejected { get; private set; }

    /// <summary>A drawing starting now, until <see cref="Stop"/>.</summary>
    internal static DrawClock Start()
    {
        var drawing = new DrawClock { outer = Now.Value };
        Now.Value = drawing;
        return drawing;
    }

    /// <summary>A drawing that took <paramref name="took"/>, with no filters: what a test of the checks counts.</summary>
    internal static DrawClock Took(TimeSpan took) => new() { Ticks = took.Ticks };

    /// <summary>A filter drew <paramref name="attempts"/> values, the last kept or not.</summary>
    internal static void Filtered(int attempts, bool kept)
    {
        if (Now.Value is { } drawing)
        {
            drawing.FilterDrew += attempts;
            drawing.FilterRejected += attempts - (kept ? 1 : 0);
        }
    }

    /// <summary>Ends the drawing, and how long it took.</summary>
    internal DrawClock Stop()
    {
        Ticks = Stopwatch.GetElapsedTime(started).Ticks;
        Now.Value = outer;
        return this;
    }
}
