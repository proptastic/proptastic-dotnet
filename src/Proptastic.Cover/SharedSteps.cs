using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Proptastic.Cover;

/// <summary>A step that writes state every run shares, and where: what it writes, what that is, the method that adds the step, and the write's file and line, where the symbols say.</summary>
/// <param name="Name">What the step writes, as written: <c>total</c>.</param>
/// <param name="Kind">What that is: <c>a mutable of the test module</c>.</param>
/// <param name="Adder">The method that adds the step, its type's full name and its own.</param>
/// <param name="Place">The write's file, line and column; none without symbols.</param>
internal sealed record SharedWrite(string Name, string Kind, string Adder, SequencePoint? Place);

/// <summary>
/// PT0014 for a compiled F# assembly: a step function, given to <c>Steps.step</c> or
/// <c>Steps.stepAsync</c>, that writes a ref cell it captures, a mutable of the test module, a
/// field of the test class it captures, or a static mutable. No schedule resets those, so the
/// steps answer otherwise when proptastic takes them again one at a time. C# has the Roslyn
/// analyzer; F# loads none, so Proptastic's targets run this after an F# build. What the step
/// calls isn't followed: a write there is the code under test's. Only reads, never writes.
/// </summary>
internal static class SharedSteps
{
    /// <summary>The types whose <c>Of</c> F#'s step words call with the step function.</summary>
    private static readonly HashSet<string> Words = new(StringComparer.Ordinal) { "Proptastic.FSharp.StepOf", "Proptastic.FSharp.StepAsyncOf" };

    /// <summary>The type that holds a ref cell's contents, as metadata names it.</summary>
    private const string Cell = "Microsoft.FSharp.Core.FSharpRef`1";

    /// <summary>The calls that write a ref cell, the cell their first argument, by type and name.</summary>
    private static readonly HashSet<(string Type, string Method)> CellWrites =
    [
        (Cell, "set_Value"), (Cell, "set_contents"),
        ("Microsoft.FSharp.Core.Operators", "op_ColonEquals"),
        ("Microsoft.FSharp.Core.Operators", "Increment"),
        ("Microsoft.FSharp.Core.Operators", "Decrement"),
    ];

    /// <summary>The writes of shared state by steps in the assembly at <paramref name="file"/>, read with its symbols where it has them.</summary>
    internal static List<SharedWrite> Writes(string file)
    {
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
        var symbols = File.Exists(Path.ChangeExtension(file, ".pdb"));
        using var module = ModuleDefinition.ReadModule(
            file, new ReaderParameters { InMemory = true, ReadSymbols = symbols, AssemblyResolver = resolver });
        return Writes(module);
    }

    /// <summary>The writes of shared state by steps in <paramref name="module"/>, each once.</summary>
    internal static List<SharedWrite> Writes(ModuleDefinition module)
    {
        var seen = new HashSet<TypeDefinition>();
        var writes = new List<SharedWrite>();
        var methods = module.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody).ToList();
        // one form of each instruction, ldloc for ldloc.0, as Stack reads them; the module is only read
        methods.ForEach(method => Mono.Cecil.Rocks.MethodBodyRocks.SimplifyMacros(method.Body));
        foreach (var method in methods)
        {
            foreach (var step in Steps(module, method).Where(seen.Add))
            {
                var adder = $"{method.DeclaringType.FullName.Replace('/', '.')}.{method.Name}";
                writes.AddRange(Scanned(module, step).SelectMany(scanned => Written(module, scanned, adder)));
            }
        }
        return writes;
    }

    /// <summary><paramref name="write"/> as the build's warning: <c>file(line,column): warning PT0014: …</c>, or an error where <paramref name="error"/>.</summary>
    internal static string Said(SharedWrite write, bool error = false)
    {
        var where = write.Place is { } place
            ? string.Create(CultureInfo.InvariantCulture, $"{place.Document.Url}({place.StartLine},{place.StartColumn}): ")
            : "";
        return $"{where}{(error ? "error" : "warning")} PT0014: this step writes {write.Name}, {write.Kind}, which every run shares and no "
            + $"schedule resets: keep it in the state steps (fun () -> …) makes [{write.Adder}]";
    }

    /// <summary>The closures <paramref name="method"/> gives F#'s step words as steps: each made there, by its constructor or its one instance.</summary>
    private static IEnumerable<TypeDefinition> Steps(ModuleDefinition module, MethodDefinition method)
    {
        foreach (var call in method.Body.Instructions.Where(instruction => instruction.OpCode.Code is Code.Call or Code.Callvirt))
        {
            var called = (MethodReference)call.Operand;
            if (!Adds(module, called))
            {
                continue;
            }
            for (var index = 0; index < called.Parameters.Count; index++)
            {
                if (IsFunction(called.Parameters[index].ParameterType) && Closure(module, Stack.Through(Stack.Argument(call, index + (called.HasThis ? 1 : 0)))) is { } closure)
                {
                    yield return closure;
                }
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="called"/> takes a step: a step word's <c>Of</c>, or the method a
    /// debug build makes of an inline step word, <c>&lt;step&gt;__debug@17</c>, in this module.
    /// </summary>
    private static bool Adds(ModuleDefinition module, MethodReference called) =>
        (called.Name == "Of" && Words.Contains(called.DeclaringType.FullName))
            || (called.Module == module && (called.Name.StartsWith("<step>", StringComparison.Ordinal) || called.Name.StartsWith("<stepAsync>", StringComparison.Ordinal)));

    private static bool IsFunction(TypeReference type) =>
        type.GetElementType().FullName.StartsWith("Microsoft.FSharp.Core.FSharpFunc`", StringComparison.Ordinal);

    /// <summary>The closure <paramref name="loaded"/> makes or loads, where it's one of this module's; else none.</summary>
    private static TypeDefinition? Closure(ModuleDefinition module, Instruction? loaded)
    {
        var type = loaded?.Operand switch
        {
            MethodReference constructor when loaded.OpCode.Code == Code.Newobj => constructor.DeclaringType,
            FieldReference { Name: "@_instance" } instance when loaded.OpCode.Code == Code.Ldsfld => instance.DeclaringType,
            _ => null,
        };
        return type?.Module == module ? type.Resolve() : null;
    }

    /// <summary>The methods of <paramref name="closure"/> that run the step, and of any state machine they start, a <c>task { }</c>'s.</summary>
    private static IEnumerable<MethodDefinition> Scanned(ModuleDefinition module, TypeDefinition closure)
    {
        var runs = closure.Methods.Where(method => method.HasBody && !method.IsConstructor).ToList();
        var machines = runs.SelectMany(method => method.Body.Instructions)
            .Where(instruction => instruction.OpCode.Code == Code.Initobj && instruction.Operand is TypeReference { } type && type.Module == module)
            .Select(instruction => ((TypeReference)instruction.Operand).Resolve())
            .SelectMany(machine => machine.Methods.Where(method => method.Name == "MoveNext" && method.HasBody));
        return runs.Concat(machines);
    }

    /// <summary>What <paramref name="method"/>, part of a step that <paramref name="adder"/> adds, writes of state every run shares.</summary>
    private static IEnumerable<SharedWrite> Written(ModuleDefinition module, MethodDefinition method, string adder)
    {
        foreach (var instruction in method.Body.Instructions)
        {
            if (Shared(module, method, instruction) is var (name, kind))
            {
                yield return new SharedWrite(name, kind, adder, Placed(method, instruction));
            }
        }
    }

    /// <summary>What <paramref name="instruction"/> writes of state every run shares, and what that is; else none.</summary>
    private static (string Name, string Kind)? Shared(ModuleDefinition module, MethodDefinition method, Instruction instruction) =>
        instruction.Operand switch
        {
            FieldReference field when instruction.OpCode.Code == Code.Stsfld && !field.Name.StartsWith("init@", StringComparison.Ordinal) =>
                (Plain(field.Name), IsModule(field.DeclaringType) ? "a mutable of the test module" : "a static mutable of the test class"),
            FieldReference field when instruction.OpCode.Code == Code.Stfld && Captured(method, Stack.Loader(instruction, 1)) =>
                (Plain(field.Name), "a field of the test class"),
            MethodReference called when instruction.OpCode.Code is Code.Call or Code.Callvirt => Called(module, method, instruction, called),
            _ => null,
        };

    /// <summary>What the call <paramref name="instruction"/> writes of state every run shares: a mutable of a module, by its setter, or a ref cell captured or a module's.</summary>
    private static (string Name, string Kind)? Called(ModuleDefinition module, MethodDefinition method, Instruction instruction, MethodReference called)
    {
        if (called.Module == module && !called.HasThis && called.Name.StartsWith("set_", StringComparison.Ordinal) && IsModule(called.DeclaringType))
        {
            return (called.Name[4..], "a mutable of the test module");
        }
        if (!CellWrites.Contains((called.DeclaringType.GetElementType().FullName, called.Name)))
        {
            return null;
        }
        var cell = Stack.Argument(instruction, 0);
        if (Captured(method, cell))
        {
            return (Plain(((FieldReference)cell!.Operand).Name), "a ref cell it captures");
        }
        return cell?.Operand switch
        {
            FieldReference field when cell.OpCode.Code == Code.Ldsfld => (Plain(field.Name), "a ref cell of the test module"),
            MethodReference getter when getter.Module == module && !getter.HasThis && getter.Name.StartsWith("get_", StringComparison.Ordinal) =>
                (getter.Name[4..], "a ref cell of the test module"),
            _ => null,
        };
    }

    /// <summary>Whether <paramref name="loaded"/> loads a field of <paramref name="method"/>'s own type: what the closure captured.</summary>
    private static bool Captured(MethodDefinition method, Instruction? loaded) =>
        loaded is { OpCode.Code: Code.Ldfld, Operand: FieldReference field } && field.DeclaringType.Resolve() == method.DeclaringType;

    /// <summary>Whether <paramref name="type"/> is an F# module, or the class F# keeps a file's top-level values in.</summary>
    private static bool IsModule(TypeReference type)
    {
        var definition = type.Resolve();
        return definition is not null
            && (definition.Name.StartsWith("<StartupCode$", StringComparison.Ordinal) || definition.Namespace.StartsWith("<StartupCode$", StringComparison.Ordinal)
                || definition.CustomAttributes.Any(IsModuleMapping));
    }

    /// <summary>
    /// Whether <paramref name="attribute"/> is F#'s <c>CompilationMapping(SourceConstructFlags.Module)</c>,
    /// read from its bytes, the flags after the prolog, as its enum is FSharp.Core's, which may not be at hand.
    /// </summary>
    private static bool IsModuleMapping(CustomAttribute attribute) =>
        attribute.AttributeType.FullName == "Microsoft.FSharp.Core.CompilationMappingAttribute"
            && attribute.GetBlob() is { Length: >= 6 } blob
            && System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(blob.AsSpan(2)) == ModuleFlag;

    /// <summary>F#'s <c>SourceConstructFlags.Module</c>.</summary>
    private const int ModuleFlag = 7;

    /// <summary>A field's name as written: <c>total@7</c> as <c>total</c>.</summary>
    private static string Plain(string name) => name.Split('@')[0];

    /// <summary>Where <paramref name="instruction"/> is in its source: the last sequence point at or before it.</summary>
    private static SequencePoint? Placed(MethodDefinition method, Instruction instruction)
    {
        var points = method.DebugInformation?.SequencePoints;
        return points?.Where(point => !point.IsHidden && point.Offset <= instruction.Offset).LastOrDefault();
    }
}
