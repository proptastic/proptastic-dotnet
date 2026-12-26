using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Proptastic.Unity;

/// <summary>An assembly Unity compiled: its name, the defines it was compiled with and the files it references.</summary>
/// <param name="name">The assembly's name, as its asmdef gives it.</param>
/// <param name="defines">The scripting defines it was compiled with.</param>
/// <param name="references">The files it was compiled against.</param>
public sealed class Compiled(string name, IReadOnlyCollection<string> defines, IReadOnlyCollection<string> references)
{
    /// <summary>The assembly's name, as its asmdef gives it.</summary>
    public string Name { get; } = name;

    /// <summary>The scripting defines it was compiled with.</summary>
    public IReadOnlyCollection<string> Defines { get; } = defines;

    /// <summary>The files it was compiled against.</summary>
    public IReadOnlyCollection<string> References { get; } = references;
}

/// <summary>
/// What Unity's editor compiles, given switch points as proptastic's build step gives them after
/// <c>dotnet build</c>: the tests that use proptastic, and the code under test, what they
/// reference, as the package's editor script lists it. Unity.Proptastic.CodeGen, the package's
/// post-processor, asks it of each assembly the editor compiles; a player's are never rewritten.
/// </summary>
public static class Rewrite
{
    /// <summary>
    /// Where the package's editor script lists the code under test, from the project's folder: the
    /// assemblies the tests reference, one name a line.
    /// </summary>
    public const string CodeUnderTest = "Library/Proptastic/CodeUnderTest.txt";

    /// <summary>The scripting define that makes an assembly code under test where the list can't be read.</summary>
    public const string Define = "PROPTASTIC_SWITCH_POINTS";

    /// <summary>
    /// The scripting define that keeps an assembly as compiled: code under test isn't rewritten,
    /// and tests switch only at Proptastic.Sync's locks and atomics, as
    /// <c>&lt;ProptasticRewrite&gt;false&lt;/ProptasticRewrite&gt;</c> says on .NET.
    /// </summary>
    public const string Kept = "PROPTASTIC_NO_SWITCH_POINTS";

    /// <summary>What a test assembly's compile warns where the list of the code under test can't be read.</summary>
    public const string Unlisted =
        "proptastic: " + CodeUnderTest + ", which says what the tests reference, can't be read, so only code compiled with "
        + Define + " defined gets switch points: the package's editor script writes it once the editor has compiled it";

    private const string Sync = "Proptastic.Sync";

    /// <summary>The code under test the editor script listed in <paramref name="project"/>; null where it can't be read.</summary>
    public static ISet<string>? Listed(string project)
    {
        try
        {
            var lines = File.ReadAllLines(Path.Combine(project, CodeUnderTest));
            return new HashSet<string>(lines.Where(line => line.Length > 0), StringComparer.Ordinal);
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether <paramref name="compiled"/> is rewritten: in the editor, and not Unity's own,
    /// <c>Unity.*</c>, the tests, and the code under test, <paramref name="listed"/>, or where
    /// there's no list, what's compiled with <see cref="Define"/>, unless it's <see cref="Kept"/>.
    /// </summary>
    public static bool Wanted(Compiled compiled, ISet<string>? listed) =>
        compiled.Defines.Contains("UNITY_EDITOR")
        && !compiled.Name.StartsWith("Unity", StringComparison.Ordinal)
        && (Tests(compiled) || (!compiled.Defines.Contains(Kept) && (listed?.Contains(compiled.Name) ?? compiled.Defines.Contains(Define))));

    /// <summary>Whether <paramref name="compiled"/> is tests that use proptastic: it references it.</summary>
    public static bool Tests(Compiled compiled) => Referenced(compiled.References, "Proptastic") is not null;

    /// <summary>
    /// <paramref name="assembly"/>, its image and its portable symbols, rewritten with switch
    /// points, or for tests that are <see cref="Kept"/>, marked to run as compiled. Tests compiled
    /// with no <paramref name="listed"/> code under test, nor <see cref="Define"/>, are marked so:
    /// steps on threads then refuse, as what they test may have no switch points.
    /// </summary>
    public static (byte[] Image, byte[] Symbols) Rewritten((byte[] Image, byte[] Symbols) assembly, Compiled compiled, ISet<string>? listed)
    {
        using var resolver = new DefaultAssemblyResolver();
        foreach (var folder in compiled.References.Select(Path.GetDirectoryName).Distinct())
        {
            resolver.AddSearchDirectory(folder);
        }
        using var image = new MemoryStream(assembly.Image);
        using var symbols = new MemoryStream(assembly.Symbols);
        using var module = ModuleDefinition.ReadModule(image, new ReaderParameters
        {
            ReadSymbols = true,
            SymbolStream = symbols,
            SymbolReaderProvider = new PortablePdbReaderProvider(),
            AssemblyResolver = resolver,
        });
        if (compiled.Defines.Contains(Kept))
        {
            KeptAsCompiled(module);
        }
        else
        {
            Switched(module, compiled, listed);
        }
        return Written(module);
    }

    /// <summary>Gives <paramref name="module"/> switch points, marking tests with no <paramref name="listed"/> code under test.</summary>
    private static void Switched(ModuleDefinition module, Compiled compiled, ISet<string>? listed)
    {
        // the Proptastic.Sync the rewritten code calls: the tests', or for code under test,
        // which references none, the one this holds, built with it
        using var held = Referenced(compiled.References, Sync) is { } file ? File.OpenRead(file) : typeof(Rewrite).Assembly.GetManifestResourceStream(Sync + ".dll")
            ?? throw new InvalidOperationException($"proptastic: the package holds no {Sync}.dll to rewrite with: install it again");
        using var sync = ModuleDefinition.ReadModule(held, new ReaderParameters { InMemory = true });
        new Cover.SwitchPoints(sync).Rewrite(module, underTest: !Tests(compiled));
        if (Tests(compiled) && listed is null && !compiled.Defines.Contains(Define))
        {
            Metadata(module, "Proptastic.CodeUnderTest", "unlisted");
        }
    }

    /// <summary>Marks <paramref name="module"/> as the .NET build marks tests kept as compiled: <c>[assembly: AssemblyMetadata("Proptastic.Rewrite", "false")]</c>.</summary>
    private static void KeptAsCompiled(ModuleDefinition module) => Metadata(module, "Proptastic.Rewrite", "false");

    /// <summary>Gives <paramref name="module"/> <c>[assembly: AssemblyMetadata(key, value)]</c>.</summary>
    private static void Metadata(ModuleDefinition module, string key, string value)
    {
        var metadata = module.ImportReference(typeof(System.Reflection.AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)]));
        var said = new CustomAttribute(metadata);
        said.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, key));
        said.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, value));
        module.Assembly.CustomAttributes.Add(said);
    }

    private static (byte[] Image, byte[] Symbols) Written(ModuleDefinition module)
    {
        using var written = new MemoryStream();
        using var writtenSymbols = new MemoryStream();
        module.Write(written, new WriterParameters
        {
            WriteSymbols = true,
            SymbolStream = writtenSymbols,
            SymbolWriterProvider = new PortablePdbWriterProvider(),
        });
        return (written.ToArray(), writtenSymbols.ToArray());
    }

    /// <summary>The reference to <paramref name="assembly"/> among <paramref name="references"/>; null where there's none.</summary>
    private static string? Referenced(IReadOnlyCollection<string> references, string assembly) =>
        references.FirstOrDefault(reference => Path.GetFileNameWithoutExtension(reference) == assembly);
}
