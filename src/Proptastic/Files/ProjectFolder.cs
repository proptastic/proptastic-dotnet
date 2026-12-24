using System;
using System.IO;
using System.Text;

namespace Proptastic.Files;

/// <summary>
/// The project's <c>.proptastic/</c> folder, where the corpus and the proposals go. The first time
/// proptastic makes it, it writes a <c>.gitignore</c> there that leaves out <c>fuzz/</c> and
/// <c>corpus/</c>, both caches, so they aren't committed by accident while the proposals are seen
/// (decisions 97 and 175). One already there is never touched, and a folder that already exists
/// gets none: a person who deleted it meant to.
/// </summary>
internal static class ProjectFolder
{
    /// <summary>The folder's name.</summary>
    internal const string Name = ".proptastic";

    /// <summary>What the <c>.gitignore</c> says, byte for byte as the contract's <c>gitignore</c> store has it.</summary>
    internal const string Gitignore =
        "# Written by proptastic when it made this folder. It's yours: edit or delete it.\n"
        + "# fuzz/ holds the inputs a search kept to start the next one from: a cache.\n"
        + "# corpus/ is a cache too, so it isn't committed: machines each grow their own.\n"
        + "# Remove its line to commit it. proposals.yaml is meant to be seen by git.\n"
        + "fuzz/\n"
        + "corpus/\n";

    /// <summary>
    /// Makes <paramref name="folder"/> and the folders above it; where one of them is a
    /// <c>.proptastic</c> folder this makes, it gets the <c>.gitignore</c>.
    /// </summary>
    internal static void Create(string folder)
    {
        if (Home(folder) is { } home && !Directory.Exists(home))
        {
            Directory.CreateDirectory(home);
            Ignore(home);
        }
        Directory.CreateDirectory(folder);
    }

    /// <summary><paramref name="folder"/>, or the nearest folder above it, named <c>.proptastic</c>; null where none is.</summary>
    private static string? Home(string folder)
    {
        for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
        {
            if (at.Name == Name)
            {
                return at.FullName;
            }
        }
        return null;
    }

    /// <summary>Writes the <c>.gitignore</c> in <paramref name="home"/>, unless one is there, as another process's may be.</summary>
    private static void Ignore(string home)
    {
        try
        {
            using var file = new FileStream(Path.Combine(home, ".gitignore"), FileMode.CreateNew, FileAccess.Write);
            file.Write(Encoding.UTF8.GetBytes(Gitignore));
        }
        catch (Exception unwritable) when (unwritable is IOException or UnauthorizedAccessException)
        {
            // another process made the folder at the same moment and wrote it first, or it can't
            // be written: either way the corpus goes on without it
        }
    }
}
