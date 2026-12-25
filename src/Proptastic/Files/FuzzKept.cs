using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic.Files;

/// <summary>What a search kept and how many features each was the first to reach, the most useful first.</summary>
internal sealed record SearchKept(IReadOnlyList<Choice[]> Kept, IReadOnlyList<int> Reached, bool Found);

/// <summary>
/// The inputs a search kept, <c>.proptastic/fuzz/&lt;name&gt;/</c> beside the corpus, the name the
/// property's (decision 90), so the next search of the property starts from them (decision 56).
/// Each is a file named by its choices' hash holding <c>choices=</c> and the choices' text, as
/// Java's are. It isn't the corpus, which every run replays: a search keeps far more than a run
/// should. A property keeps at most <c>PROPTASTIC_FUZZ_KEEP</c> inputs, and past that the least
/// useful go first (decision 99).
/// </summary>
internal static class FuzzKept
{
    private const string Line = "choices=";

    /// <summary>The folder of the property <paramref name="id"/> under <paramref name="root"/>.</summary>
    internal static string Folder(string root, string id) => Path.Combine(root, FileNames.Of(id));

    /// <summary>What was kept in <paramref name="folder"/>, in order of the files' names; none where nothing was. A file it can't read is left out.</summary>
    internal static List<Choice[]> Read(string folder)
    {
        var read = new List<Choice[]>();
        if (!Directory.Exists(folder))
        {
            return read;
        }
        foreach (var file in Directory.EnumerateFiles(folder, "*.txt").Order(StringComparer.Ordinal))
        {
            if (File.ReadLines(file).FirstOrDefault(line => line.StartsWith(Line, StringComparison.Ordinal)) is not { } line)
            {
                continue;
            }
            try
            {
                read.Add([.. ChoiceSequence.Parse(line[Line.Length..]).Choices]);
            }
            catch (ChoicesException)
            {
                // a file it can't read is left out, as the corpus leaves one out
            }
        }
        return read;
    }

    /// <summary>
    /// Writes what <paramref name="search"/> kept into <paramref name="folder"/>, each input once,
    /// at most <paramref name="cap"/>. Past the cap, the least useful go first: the inputs there
    /// already that the search didn't keep; then those it kept that first reached the fewest
    /// features, the longest first, then the latest. A search that found a counterexample stopped
    /// before it ran every input there, so those are kept still, and only its own past the cap go.
    /// </summary>
    internal static void Write(string folder, SearchKept search, int cap)
    {
        if (cap == 0)
        {
            return;
        }
        ProjectFolder.Create(folder);
        var files = Files(search);
        var there = Directory.EnumerateFiles(folder, "*.txt").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToList();
        var keep = Keep(search.Found, [.. files.Keys], there, cap);
        foreach (var name in there.Where(name => !keep.Contains(name)))
        {
            File.Delete(Path.Combine(folder, name));
        }
        foreach (var (name, text) in files.Where(file => keep.Contains(file.Key)))
        {
            var at = Path.Combine(folder, name);
            if (!File.Exists(at))
            {
                File.WriteAllText(at, Line + text + "\n");
            }
        }
    }

    /// <summary>The search's inputs by their files' names, the most useful first, each once.</summary>
    private static Dictionary<string, string> Files(SearchKept search)
    {
        var files = new Dictionary<string, string>();
        var order = Enumerable.Range(0, search.Kept.Count)
            .Select(place => (place, text: new ChoiceSequence(search.Kept[place]).Text))
            .OrderByDescending(input => search.Reached[input.place])
            .ThenBy(input => input.text.Length)
            .ThenBy(input => input.place);
        foreach (var (_, text) in order)
        {
            files.TryAdd(FileNames.Hex(text, 8) + ".txt", text);
        }
        return files;
    }

    /// <summary>
    /// The files to keep: after a search that ran to its end, at most the cap, its own first, then
    /// those there already in order of their names; after one that found a counterexample, every
    /// file there, and its own while they fit.
    /// </summary>
    private static HashSet<string> Keep(bool found, List<string> searched, List<string> there, int cap)
    {
        var keep = found ? new HashSet<string>(there) : [.. searched.Take(cap)];
        if (!found)
        {
            keep.UnionWith(there.Where(name => !searched.Contains(name)).Take(Math.Max(0, cap - keep.Count)));
        }
        keep.UnionWith(searched.Where(name => !keep.Contains(name)).Take(Math.Max(0, cap - keep.Count)).ToList());
        return keep;
    }
}
