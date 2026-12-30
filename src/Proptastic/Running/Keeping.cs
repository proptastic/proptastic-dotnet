using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Json;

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
    /// <summary>Whether the property writes its event and its manifest line: <c>PROPTASTIC_EVENTS</c>.</summary>
    private bool events = true;

    /// <summary>The test project's folder, where it was found.</summary>
    private string? project;

    /// <summary>What the property <paramref name="asked"/> keeps; null where it has no id to keep it under.</summary>
    internal static Keeping? For(Asked asked)
    {
        if (asked.Identity is not { } identity)
        {
            return null;
        }
        var assembly = Folders.AssemblyFolder(asked.Tests);
        var project = Projects.Of(asked.At.Path ?? "", assembly);
        var folder = Folders.Kept(assembly, project);
        Folders.HiddenFromGodot(folder);
        var corpus = Folders.Corpus(project, folder) is { } root && asked.CorpusKey is { } key
            ? new PropertyCorpus(Files.Corpus.Folder(root, key), key, asked.Shape, Settings.Records())
            : null;
        return new Keeping(folder, identity.Id, Settings.Replays(), corpus) { events = Settings.Events(), project = project };
    }

    /// <summary>This, but adding no failing input to the corpus: a replay token's came from somewhere else.</summary>
    internal Keeping WithoutCorpus() => new(folder, property, replay, corpus: null) { events = events, project = project };

    /// <summary>proptastic's folder: <c>PROPTASTIC_DIR</c>, else the project's <c>bin/proptastic</c>.</summary>
    internal string Folder => folder;

    /// <summary>The folder of the inputs a search of the property keeps.</summary>
    internal string FuzzFolder => FuzzKept.Folder(Folders.Fuzz(project, folder), property);

    /// <summary>
    /// Where <paramref name="at"/> is, as the manifest's <c>at</c> says it: the file from the
    /// project's folder, <c>/</c> between folders, and the line; null where the project or the
    /// line isn't known.
    /// </summary>
    internal (string Path, int Line)? Place((string Path, int Line) at)
    {
        if (project is null || at.Line < 1 || Projects.OnDisk(at.Path, project) is not { } file)
        {
            return null;
        }
        return (Path.GetRelativePath(project, file).Replace('\\', '/'), at.Line);
    }

    /// <summary>
    /// Where the chain checked at <paramref name="at"/> starts, as the manifest's <c>at</c> says
    /// it: <see cref="Place"/>, its line that of the chain's <c>ForAll(</c>.
    /// </summary>
    internal (string Path, int Line)? ChainPlace((string Path, int Line) at) =>
        Place(at) is var (path, line) && project is not null && Projects.OnDisk(at.Path, project) is { } file
            ? (path, ChainStart.Line(file, line))
            : null;

    /// <summary>Records the property's line in the manifest, when events are on.</summary>
    internal void Manifest(JsonObject line)
    {
        if (events)
        {
            Quietly(() =>
            {
                Files.Manifest.Record(folder, line);
                return true;
            });
        }
    }

    /// <summary>Writes the property's event, over its last, when events are on.</summary>
    internal void Event(JsonObject @event)
    {
        if (events)
        {
            Quietly(() =>
            {
                Events.Write(folder, property, @event);
                return true;
            });
        }
    }

    /// <summary>The corpus's entries, fewer choices first, once its folder says its property; none without a corpus.</summary>
    internal IReadOnlyList<Entry> Entries() => corpus is null
        ? []
        : Quietly(() =>
        {
            Files.Corpus.Describe(corpus.Folder, corpus.Key, corpus.Shape);
            return Files.Corpus.Entries(corpus.Folder);
        }) ?? [];

    /// <summary>
    /// With <c>PROPTASTIC_CORPUS_REKEY=true</c>, each stale entry whose choices still
    /// <paramref name="decode"/> the same under the domains as they are now is written again under
    /// them, so a domain changed in some other way doesn't leave the corpus stale.
    /// </summary>
    internal void Rekey(Func<Entry, bool> decode)
    {
        if (corpus is null || !Settings.Rekeys())
        {
            return;
        }
        Quietly(() =>
        {
            foreach (var entry in Files.Corpus.Entries(corpus.Folder).Where(entry => Stale(entry) && decode(entry)))
            {
                Files.Corpus.Rekey(corpus.Folder, entry, Files.Corpus.Fingerprint(corpus.Shape));
            }
            return true;
        });
    }

    /// <summary>Whether <paramref name="entry"/> was found under other domains than the property's now, so its choices may draw another input.</summary>
    internal bool Stale(Entry entry) => corpus is not null && entry.Domain != Files.Corpus.Fingerprint(corpus.Shape);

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

    /// <summary>
    /// Saves <paramref name="choices"/>, found from <paramref name="seed"/>, to replay first next
    /// time, with <paramref name="tzdb"/> where it drew a value in a region zone; the id it was
    /// saved under, or would have been.
    /// </summary>
    internal string Save(Seed seed, ChoiceSequence choices, string? tzdb = null) =>
        (replay ? Quietly(() => Counterexamples.Save(folder, property, (seed, choices), tzdb)) : null)
        ?? Counterexamples.Id(property, choices.Text);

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
