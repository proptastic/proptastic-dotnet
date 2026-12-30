using System;
using System.Collections.Generic;
using System.Threading;

namespace Proptastic.Running;

/// <summary>
/// What the environment says a run is: each setting of the table <see cref="Setting"/> keeps,
/// and <c>COLUMNS</c>. A blank variable counts as not set.
/// </summary>
internal static class Settings
{
    /// <summary>The settings a scope says, over the environment's, for the code it runs; null outside one.</summary>
    private static readonly AsyncLocal<IReadOnlyDictionary<string, string>?> Scoped = new();

    /// <summary>
    /// What <paramref name="variable"/> says: the scope's value where one says it, else the
    /// environment's; null where neither does, or it's blank.
    /// </summary>
    internal static string? Said(string variable)
    {
        var said = Scoped.Value is { } scoped && scoped.TryGetValue(variable, out var value)
            ? value
            : Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrWhiteSpace(said) ? null : said;
    }

    /// <summary>
    /// Runs what follows, until the scope is disposed, with <paramref name="settings"/> over the
    /// scope's own and the environment's, as Java's system properties win over its variables,
    /// without changing the process's environment: each async flow has its own, so tests running
    /// at once can each name their own folders, and a scope inside another keeps what it doesn't
    /// say over.
    /// </summary>
    internal static IDisposable Within(IReadOnlyDictionary<string, string> settings)
    {
        var outer = Scoped.Value;
        var layered = outer is null ? new Dictionary<string, string>() : new Dictionary<string, string>(outer);
        foreach (var (variable, value) in settings)
        {
            layered[variable] = value;
        }
        Scoped.Value = layered;
        return new Restore(() => Scoped.Value = outer);
    }

    /// <summary>Whether replay is on: the saved counterexample tried first, and saved, unless <c>PROPTASTIC_REPLAY</c> says <c>false</c>.</summary>
    internal static bool Replays() => Setting.Replay.UnlessFalse();

    /// <summary>
    /// The one input to run in place of every other, where <c>PROPTASTIC_REPLAY</c> is a replay
    /// token (decision 226); null where it says anything else. A token cut short, or of a later
    /// form, is refused, as running anything else in its place would pass for a replay.
    /// </summary>
    internal static Files.Token? Token()
    {
        if (Setting.Replay.Said() is not { } said || !Files.Token.LooksLike(said))
        {
            return null;
        }
        return Files.Token.Parse(said) ?? throw new ArgumentException(
            $"proptastic: {Setting.Replay.Variable} is {said}, which isn't a whole replay token: copy all of it from the failure's replay line, pt1_ and what follows");
    }

    /// <summary>Whether a failure is shrunk, unless <c>PROPTASTIC_SHRINK</c> says <c>false</c>.</summary>
    internal static bool Shrinks() => Setting.Shrink.UnlessFalse();

    /// <summary>Whether stale corpus entries that still decode are written again under the domains as they are now: <c>PROPTASTIC_CORPUS_REKEY=true</c>.</summary>
    internal static bool Rekeys() => Setting.CorpusRekey.Checked() == "true";

    /// <summary>
    /// Whether each failing input is added to the corpus: <c>PROPTASTIC_CORPUS_RECORD</c>, else
    /// only in the <c>nightly</c> profile.
    /// </summary>
    internal static bool Records() => Setting.CorpusRecord.Checked() switch
    {
        "true" => true,
        "false" => false,
        _ => Profile() == "nightly",
    };

    /// <summary>Whether events are on, unless <c>PROPTASTIC_EVENTS</c> says <c>false</c>: each property's event and its manifest line, off on a mutant's run.</summary>
    internal static bool Events() => Setting.Events.UnlessFalse();

    /// <summary>The profile, <c>PROPTASTIC_PROFILE</c>: <c>local</c> unless it says <c>pr</c> or <c>nightly</c>.</summary>
    internal static string Profile() => Setting.Profile.Checked() ?? "local";

    /// <summary>Whether the corpus's entries count among a run's tries: in every profile but <c>pr</c>, which runs every entry, then the chain's tries (decision 208).</summary>
    internal static bool EntriesCounted() => Profile() != "pr";

    /// <summary>The tries a property makes when nothing says.</summary>
    internal const int TriesByDefault = 100;

    /// <summary>How many times its tries a property makes in the <c>nightly</c> profile.</summary>
    internal const int NightlyFactor = 10;

    /// <summary>
    /// The tries a property whose chain says <paramref name="chain"/> makes: what
    /// <c>PROPTASTIC_TRIES</c> says, over the profile's, which are the chain's, else 100, and ten
    /// times that in <c>nightly</c>.
    /// </summary>
    internal static int Tries(int? chain)
    {
        var asked = chain ?? TriesByDefault;
        return Setting.Tries.Number() ?? (Profile() == "nightly" ? asked * NightlyFactor : asked);
    }

    /// <summary>
    /// The seed <c>PROPTASTIC_SEED</c> says, if it says one; refused where it says something else,
    /// with <paramref name="rerun"/>'s line for the seed meant, where it gives one.
    /// </summary>
    internal static Seed? SeedSaid(Func<Seed, string?>? rerun = null)
    {
        var said = Setting.Seed.Said();
        if (said is null)
        {
            return null;
        }
        return Seed.Parse(said) ?? throw new ArgumentException(Seed.Refusal(said, "PROPTASTIC_SEED", rerun));
    }

    /// <summary>The most time a property may spend trying, <c>PROPTASTIC_BUDGET</c>; null where it says none.</summary>
    internal static TimeSpan? Budget() => Setting.Budget.Checked() is { } said ? Durations.Read(said) : null;

    /// <summary>How often <c>Require</c> may call a share wrongly, about each label in a run, unless said: one in a billion (decision 107).</summary>
    internal const double CertaintyByDefault = 1e-9;

    /// <summary>How often <c>Require</c> may call a share wrongly: <c>PROPTASTIC_CERTAINTY</c>, else one in a billion.</summary>
    internal static double Certainty() =>
        Setting.Certainty.Checked() is { } said ? double.Parse(said, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture) : CertaintyByDefault;

    /// <summary>Whether <c>PROPTASTIC_NUMBERS=decimal</c> writes every whole number in decimal, not by a bound's name or in hex (decision 206).</summary>
    internal static bool NumbersInDecimal() => Setting.Numbers.Checked() == "decimal";

    /// <summary>Whether a <c>Require</c> share still unsure at the cap fails the property: <c>PROPTASTIC_INCOMPLETE=fail</c>.</summary>
    internal static bool IncompleteFails() => Setting.Incomplete.Checked() == "fail";

    /// <summary>How many times the explain phase draws each draw and part afresh unless said (decision 89).</summary>
    internal const int RedrawsByDefault = 20;

    /// <summary>
    /// How many times the explain phase draws each draw and part afresh: what
    /// <c>PROPTASTIC_REDRAWS</c> says, 0 turning it off; else 20.
    /// </summary>
    internal static int Redraws() => Setting.Redraws.Number() ?? RedrawsByDefault;

    /// <summary>The width a failure is printed to.</summary>
    internal static int Width() => Report.Block.LineWidth(Said("COLUMNS"));

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
