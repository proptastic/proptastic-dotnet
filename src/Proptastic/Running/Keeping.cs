using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Choices;
using Proptastic.Files;

namespace Proptastic.Running;

/// <summary>
/// What one property keeps between runs: in proptastic's folder, the counterexample its last run
/// saved, replayed first and deleted once it passes; and its corpus, the inputs worth trying
/// before any random one. <c>PROPTASTIC_REPLAY=false</c> neither replays nor saves a
/// counterexample; <c>PROPTASTIC_CORPUS=off</c> keeps no corpus, and
/// <c>PROPTASTIC_CORPUS_RECORD</c> adds each failing input to it. A file that can't be read or
/// written never fails a test: the failure's message already says all a person needs, and the
/// files are a convenience.
/// </summary>
internal sealed class Keeping(string folder, string property, bool replay, PropertyCorpus? corpus)
{
    /// <summary>What the property <paramref name="asked"/> keeps; null where it has no id to keep it under.</summary>
    internal static Keeping? For(Asked asked)
    {
        if (asked.Identity is not { } identity)
        {
            return null;
        }
        var assembly = Folders.AssemblyFolder(asked.Tests);
        var project = Projects.Of(asked.File, assembly);
        var folder = Folders.Kept(assembly, project);
        var corpus = Folders.Corpus(project, folder) is { } root
            ? new PropertyCorpus(Files.Corpus.Folder(root, identity.Id), identity.Id, asked.Shape, Settings.Records())
            : null;
        return new Keeping(folder, identity.Id, Settings.Replays(), corpus);
    }

    /// <summary>The corpus's entries, fewer choices first, once its folder says its property; none without a corpus.</summary>
    internal IReadOnlyList<Entry> Entries() => corpus is null
        ? []
        : Quietly(() =>
        {
            Files.Corpus.Describe(corpus.Folder, corpus.Key, corpus.Shape);
            return Files.Corpus.Entries(corpus.Folder);
        }) ?? [];

    /// <summary>Adds a failing input to the corpus, with <paramref name="input"/> as the failure shows it, when failing inputs are recorded.</summary>
    internal void Record(ChoiceSequence choices, Func<string> input)
    {
        if (corpus is { Records: true })
        {
            Quietly(() =>
            {
                Files.Corpus.Add(corpus.Folder, choices, input(), Files.Corpus.Fingerprint(corpus.Shape));
                return true;
            });
        }
    }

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

/// <summary>A property's corpus: its folder, its key, its domains' shape, and whether failing inputs are added to it.</summary>
internal sealed record PropertyCorpus(string Folder, string Key, string Shape, bool Records);
