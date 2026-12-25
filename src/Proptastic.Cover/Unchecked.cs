using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace Proptastic.Cover;

/// <summary>A test that returns a property it never checked, and where it is: its file and line, where the symbols say.</summary>
/// <param name="Test">The test method, its type's full name and its own.</param>
/// <param name="Property">The property type it returns, <c>Property</c>, <c>StatefulProperty</c> or <c>ThreadedProperty</c>.</param>
/// <param name="File">The file its body starts in; none without symbols.</param>
/// <param name="Line">The line its body starts on; 0 without symbols.</param>
/// <param name="Column">The column its body starts at; 0 without symbols.</param>
internal sealed record UncheckedTest(string Test, string Property, string? File, int Line, int Column);

/// <summary>
/// PT0013 for a compiled assembly, whatever language it was written in: a test method (xUnit's,
/// NUnit's or MSTest's attribute, or one derived from them) that returns a property, or a Task,
/// ValueTask or F# Async of one, runs nothing and passes. C# has the Roslyn analyzer; F# loads
/// none, so Proptastic's targets run this after an F# build, and Unity's ILPostProcessor can call
/// <see cref="Tests(ModuleDefinition)"/> on the module it's given. Only reads, never writes.
/// </summary>
internal static class Unchecked
{
    /// <summary>The property types not yet checked, as metadata names them, but for their arity.</summary>
    private static readonly HashSet<string> Properties = new(StringComparer.Ordinal) { "Property", "StatefulProperty", "ThreadedProperty" };

    /// <summary>
    /// The namespaces a property type is in: the core's, which C# and F# alike can return, and the
    /// F# package's, whose <c>forAll</c> returns its own.
    /// </summary>
    private static readonly HashSet<string> Namespaces = new(StringComparer.Ordinal) { "Proptastic", "Proptastic.FSharp" };

    /// <summary>The types a test may wrap what it returns in, which the test framework awaits and then drops.</summary>
    private static readonly HashSet<string> Wrappers = new(StringComparer.Ordinal)
    {
        "System.Threading.Tasks.Task`1",
        "System.Threading.Tasks.ValueTask`1",
        "Microsoft.FSharp.Control.FSharpAsync`1",
    };

    /// <summary>The attributes that make a method a test, by their class's name or one it derives from.</summary>
    private static readonly HashSet<string> TestAttributes = new(StringComparer.Ordinal)
    {
        "FactAttribute", "TheoryAttribute", "TestAttribute", "TestCaseAttribute", "TestCaseSourceAttribute",
        "TestMethodAttribute", "DataTestMethodAttribute",
    };

    /// <summary>The tests in the assembly at <paramref name="file"/> that return a property never checked, read with its symbols where it has them.</summary>
    internal static List<UncheckedTest> Tests(string file)
    {
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
        var symbols = System.IO.File.Exists(Path.ChangeExtension(file, ".pdb"));
        using var module = ModuleDefinition.ReadModule(
            file, new ReaderParameters { InMemory = true, ReadSymbols = symbols, AssemblyResolver = resolver });
        return Tests(module);
    }

    /// <summary>The tests in <paramref name="module"/> that return a property never checked.</summary>
    internal static List<UncheckedTest> Tests(ModuleDefinition module) =>
        [.. module.GetTypes()
            .SelectMany(type => type.Methods)
            .Where(method => method.CustomAttributes.Any(IsTest))
            .Select(method => (Method: method, Property: Returned(method.ReturnType)))
            .Where(test => test.Property is not null)
            .Select(test => Placed(test.Method, test.Property!))];

    /// <summary><paramref name="test"/> as the build's warning: <c>file(line,column): warning PT0013: …</c>, or an error where <paramref name="error"/>.</summary>
    internal static string Said(UncheckedTest test, bool error = false)
    {
        var where = test.File is null
            ? "" : string.Create(CultureInfo.InvariantCulture, $"{test.File}({test.Line},{test.Column}): ");
        return $"{where}{(error ? "error" : "warning")} PT0013: this {test.Property} is returned by a test, never checked, "
            + $"so it runs nothing and its test passes: end it with |> check (fun … -> …) [{test.Test}]";
    }

    /// <summary>The property type <paramref name="type"/> is, or wraps in a Task, ValueTask or Async; else none.</summary>
    private static string? Returned(TypeReference type)
    {
        if (type is not GenericInstanceType generic)
        {
            return null;
        }
        var element = generic.ElementType;
        if (Namespaces.Contains(element.Namespace) && Properties.Contains(Unarity(element.Name)))
        {
            return Unarity(element.Name);
        }
        return Wrappers.Contains(element.FullName) ? Returned(generic.GenericArguments[0]) : null;
    }

    private static string Unarity(string name) => name.Split('`')[0];

    /// <summary>Whether <paramref name="attribute"/>'s class, or one it derives from, is a test framework's test attribute.</summary>
    private static bool IsTest(CustomAttribute attribute)
    {
        TypeReference? type = attribute.AttributeType;
        while (type is not null)
        {
            if (TestAttributes.Contains(type.Name))
            {
                return true;
            }
            type = Resolved(type)?.BaseType;
        }
        return false;
    }

    /// <summary><paramref name="type"/>'s definition, where its assembly can be found beside the one read; else none.</summary>
    private static TypeDefinition? Resolved(TypeReference type)
    {
        try
        {
            return type.Resolve();
        }
        catch (AssemblyResolutionException)
        {
            return null;
        }
    }

    /// <summary><paramref name="method"/>, which returns <paramref name="property"/>, with the place its body starts.</summary>
    private static UncheckedTest Placed(MethodDefinition method, string property)
    {
        var test = $"{method.DeclaringType.FullName.Replace('/', '.')}.{method.Name}";
        var first = method.DebugInformation?.SequencePoints.FirstOrDefault(point => !point.IsHidden);
        return first is null
            ? new(test, property, null, 0, 0)
            : new(test, property, first.Document.Url, first.StartLine, first.StartColumn);
    }
}
