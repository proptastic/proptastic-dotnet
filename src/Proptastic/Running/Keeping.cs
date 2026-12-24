using System;
using System.IO;
using Proptastic.Choices;
using Proptastic.Files;

namespace Proptastic.Running;

/// <summary>
/// What one property keeps between runs, in proptastic's folder: the counterexample its last run
/// saved, replayed first and deleted once it passes. <c>PROPTASTIC_REPLAY=false</c> neither
/// replays nor saves one. A file that can't be read or written never fails a test: the failure's
/// message already says all a person needs, and the files are a convenience.
/// </summary>
internal sealed class Keeping(string folder, string property, bool replay)
{
    /// <summary>What the property <paramref name="asked"/> keeps; null where it has no id to keep it under.</summary>
    internal static Keeping? For(Asked asked) =>
        asked.Identity is { } identity ? new Keeping(Folders.Kept(asked.Tests), identity.Id, Settings.Replays()) : null;

    /// <summary>The counterexample the last run saved, to replay first; null when there's none, or replay is off.</summary>
    internal Saved? Saved() => replay ? Quietly(() => Counterexamples.Read(folder, property)) : null;

    /// <summary>Saves <paramref name="choices"/>, found from <paramref name="seed"/>, to replay first next time.</summary>
    internal void Save(Seed seed, ChoiceSequence choices)
    {
        if (replay)
        {
            Quietly(() => Counterexamples.Save(folder, property, seed, choices));
        }
    }

    /// <summary>Deletes the saved counterexample, which passed.</summary>
    internal void Passed() => Quietly<object?>(() =>
    {
        Counterexamples.Delete(folder, property);
        return null;
    });

    private static T? Quietly<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (Exception unwritable) when (unwritable is IOException or UnauthorizedAccessException)
        {
            return default;
        }
    }
}
