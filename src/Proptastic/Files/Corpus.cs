using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic.Files;

/// <summary>An input kept in the corpus: its file's name without <c>.txt</c>, its choices, and the fingerprint of the domains it was found under.</summary>
internal sealed record Entry(string Hash, ChoiceSequence Choices, string Domain);

/// <summary>
/// The corpus, <c>.proptastic/corpus/</c> beside the test project's <c>.csproj</c>
/// (<c>PROPTASTIC_CORPUS</c>): inputs worth trying first, a cache a fuzz run rebuilds. One folder
/// a property, named by its key; each entry a file named by its choices' hash, so the same input
/// found twice is one entry:
/// <code>
/// proptastic.corpus/v1
/// choices=1/1 124/255 0/1
/// domain=3f1c0a9e2b7d4c65
/// input=xs = [124]
/// </code>
/// <c>domain</c> is the fingerprint of the property's domains when the entry was found: under
/// another, the entry is stale, as its choices may draw another input. <c>property.txt</c> in the
/// folder names the key and the domains' shape, so a folder no property uses can be found.
/// </summary>
internal static class Corpus
{
    /// <summary>An entry's first line: the format and its major version.</summary>
    internal const string Header = "proptastic.corpus/v1";

    /// <summary>A folder's description of its property.</summary>
    internal const string Description = "property.txt";

    /// <summary>The folder of the property whose corpus key is <paramref name="key"/>, under the corpus <paramref name="root"/>.</summary>
    internal static string Folder(string root, string key) => Path.Combine(root, FileNames.Of(key));

    /// <summary>The fingerprint of domains of <paramref name="shape"/>: 16 hex digits of the SHA-256 of <c>proptastic.domains/v1 </c> and the shape.</summary>
    internal static string Fingerprint(string shape) => FileNames.Hex("proptastic.domains/v1 " + shape, 8);

    /// <summary>An entry's name, without <c>.txt</c>: 16 hex digits of the SHA-256 of <c>choices=</c> and the choices' text (<c>counterexamples.corpusNames</c>).</summary>
    internal static string Hash(ChoiceSequence choices) => FileNames.Hex("choices=" + choices.Text, 8);

    /// <summary>Writes <c>property.txt</c> in <paramref name="folder"/>, unless it says this already: the key, the fingerprint and the shape.</summary>
    internal static void Describe(string folder, string key, string shape)
    {
        var file = Path.Combine(folder, Description);
        var said = $"key={key}\ndomain={Fingerprint(shape)}\nshape={shape}\n";
        if (Writing.ReadIfThere(file) != said)
        {
            ProjectFolder.Create(folder);
            Writing.Replace(file, said);
        }
    }

    /// <summary>The entries in <paramref name="folder"/>, fewer choices first, then smaller; none where there's no folder. A file that isn't an entry is left out.</summary>
    internal static List<Entry> Entries(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }
        var entries = Directory.EnumerateFiles(folder, "*.txt")
            .Where(file => Path.GetFileName(file) != Description)
            .Select(file => Writing.ReadIfThere(file) is { } text ? Parse(Path.GetFileNameWithoutExtension(file), text) : null)
            .OfType<Entry>();
        return [.. entries.Order(Comparer<Entry>.Create(Shortlex))];
    }

    /// <summary>An entry file's text: its header, its choices, the fingerprint and the input as the failure shows it, each line break written <c>\n</c>.</summary>
    internal static string Text(ChoiceSequence choices, string input, string fingerprint) =>
        $"{Header}\nchoices={choices}\ndomain={fingerprint}\ninput={input.Replace("\n", "\\n", StringComparison.Ordinal)}\n";

    /// <summary>
    /// Adds an input found under domains of <paramref name="fingerprint"/> to <paramref name="folder"/>,
    /// unless it's there under it already; one there under another, stale, is written again.
    /// </summary>
    internal static void Add(string folder, ChoiceSequence choices, string input, string fingerprint)
    {
        var file = Path.Combine(folder, Hash(choices) + ".txt");
        if (Writing.ReadIfThere(file) is { } text && Parse(Hash(choices), text) is { } there && there.Domain == fingerprint)
        {
            return;
        }
        ProjectFolder.Create(folder);
        Writing.Replace(file, Text(choices, input, fingerprint));
    }

    /// <summary>
    /// Writes <paramref name="entry"/> again under <paramref name="fingerprint"/>, its input kept:
    /// its choices decode the same under domains that changed in some other way, so it's still the
    /// input it was. A file gone or unreadable is left as it is.
    /// </summary>
    internal static void Rekey(string folder, Entry entry, string fingerprint)
    {
        var file = Path.Combine(folder, entry.Hash + ".txt");
        if (Writing.ReadIfThere(file) is not { } text)
        {
            return;
        }
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => !line.StartsWith("domain=", StringComparison.Ordinal)).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }
        var choices = lines.FindIndex(line => line.StartsWith("choices=", StringComparison.Ordinal));
        lines.Insert(choices < 0 ? lines.Count : choices + 1, "domain=" + fingerprint);
        Writing.Replace(file, string.Join('\n', lines) + "\n");
    }

    /// <summary>An entry file's text, named <paramref name="hash"/>; null where it holds no choices that keep their grammar.</summary>
    internal static Entry? Parse(string hash, string text)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var choices = lines.FirstOrDefault(line => line.StartsWith("choices=", StringComparison.Ordinal));
        if (choices is null)
        {
            return null;
        }
        try
        {
            var domain = lines.FirstOrDefault(line => line.StartsWith("domain=", StringComparison.Ordinal));
            return new Entry(hash, ChoiceSequence.Parse(choices["choices=".Length..]), domain?["domain=".Length..].Trim() ?? "");
        }
        catch (ChoicesException)
        {
            return null;
        }
    }

    /// <summary>Fewer choices first, then the lower value where they first differ, then the name.</summary>
    private static int Shortlex(Entry first, Entry second)
    {
        var (one, other) = (first.Choices.Choices, second.Choices.Choices);
        if (one.Length != other.Length)
        {
            return one.Length.CompareTo(other.Length);
        }
        var differ = Enumerable.Range(0, one.Length).FirstOrDefault(place => one[place].Value != other[place].Value, -1);
        return differ >= 0 ? one[differ].Value.CompareTo(other[differ].Value) : string.CompareOrdinal(first.Hash, second.Hash);
    }
}
