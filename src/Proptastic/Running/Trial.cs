using System;
using System.Diagnostics;

namespace Proptastic.Running;

/// <summary>What a run's tries are drawn from and told to, and its budget, with the clock it's spent on.</summary>
internal sealed record Trial(Inputs Inputs, Seed Seed, (Keeping? Keeping, Telling Telling) Files, (TimeSpan? Budget, Stopwatch Clock) Spending)
{
    internal Keeping? Keeping => Files.Keeping;

    internal Telling Telling => Files.Telling;

    internal TimeSpan? Budget => Spending.Budget;

    internal Stopwatch Clock => Spending.Clock;
}
