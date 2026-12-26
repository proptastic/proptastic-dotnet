using System;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Proptastic.Cover;

/// <summary>
/// F#'s ref cells, read and written as fields are: a cell's contents are a field of FSharp.Core's
/// <c>FSharpRef</c>, which the build step doesn't rewrite, so each call that reads or writes them
/// in rewritten code, <c>cell.Value</c>, <c>!cell</c>, <c>cell := …</c> and what F# makes of
/// them, is where a point goes, as before a field's read or write. <c>incr</c> and <c>decr</c>
/// read and write in one call, which a debug build keeps, so each is taken apart into its read
/// and its write, a point before each.
/// </summary>
internal static class RefCells
{
    /// <summary>The type that holds a ref cell's contents, as metadata names it.</summary>
    internal const string Cell = "Microsoft.FSharp.Core.FSharpRef`1";

    /// <summary>F#'s operators on a cell, as metadata names them.</summary>
    private const string Operators = "Microsoft.FSharp.Core.Operators";

    /// <summary>What a call of these does to the cell it's given, by its type and its name.</summary>
    private static readonly Dictionary<(string Type, string Method), string> Verbs = new()
    {
        [(Cell, "get_Value")] = "reads",
        [(Cell, "get_contents")] = "reads",
        [(Cell, "set_Value")] = "writes",
        [(Cell, "set_contents")] = "writes",
        [(Operators, "op_Dereference")] = "reads",
        [(Operators, "op_ColonEquals")] = "writes",
    };

    /// <summary>F#'s <c>incr</c> and <c>decr</c>, by their names in metadata: what each adds.</summary>
    private static readonly Dictionary<string, int> Steps = new() { ["Increment"] = 1, ["Decrement"] = -1 };

    /// <summary>
    /// What <paramref name="called"/> does to a cell, where it reads or writes one: <c>reads</c>,
    /// <c>writes</c>, or <c>adds</c> for <c>incr</c> and <c>decr</c>; else none.
    /// </summary>
    internal static string? Does(MethodReference called)
    {
        var type = called.DeclaringType.GetElementType().FullName;
        if (Verbs.TryGetValue((type, called.Name), out var verb))
        {
            return verb;
        }
        return type == Operators && Steps.ContainsKey(called.Name) && called.Parameters.Count == 1 ? "adds" : null;
    }

    /// <summary>
    /// The cell <paramref name="call"/> is given, named as a failure shows it: the field, local or
    /// parameter that holds it, <c>Counter.count</c>, as loaded just before; else <c>a ref cell</c>.
    /// </summary>
    internal static string Named(Instruction call, MethodDefinition method)
    {
        var loaded = Stack.Argument(call, 0);
        return loaded?.Operand switch
        {
            FieldReference field when loaded.OpCode.Code is Code.Ldfld or Code.Ldsfld => $"{Holder(field.DeclaringType)}.{field.Name}",
            VariableDefinition local when method.DebugInformation.TryGetName(local, out var name) => name,
            ParameterDefinition parameter when loaded.OpCode.Code == Code.Ldarg && parameter.Name.Length > 0 => parameter.Name,
            _ => "a ref cell",
        };
    }

    /// <summary>A type's name as F# writes it: a closure's, <c>Next@12</c>, as the type it's in.</summary>
    private static string Holder(TypeReference type) =>
        type.Name.Contains('@') && type.DeclaringType is { } outer ? Holder(outer) : type.Name;

    /// <summary>
    /// <c>incr</c> or <c>decr</c>, the call <paramref name="instruction"/>, taken apart into its
    /// read and its write of the cell, each after the point <paramref name="point"/> makes of its verb.
    /// </summary>
    internal static void TakeApart(ModuleDefinition module, MethodBody body, Instruction instruction, Func<string, List<Instruction>> point)
    {
        var called = (MethodReference)instruction.Operand;
        var cell = (GenericInstanceType)called.Parameters[0].ParameterType;
        var contents = Contents(cell.ElementType);
        var get = Getter(module, cell, contents);
        var set = Setter(module, cell, contents);
        List<Instruction> apart =
        [
            Instruction.Create(OpCodes.Dup),
            .. point("reads"),
            Instruction.Create(OpCodes.Call, get),
            Instruction.Create(OpCodes.Ldc_I4, Steps[called.Name]),
            Instruction.Create(OpCodes.Add),
            .. point("writes"),
            Instruction.Create(OpCodes.Call, set),
        ];
        Il.Before(body, instruction, apart);
        body.GetILProcessor().Remove(apart[^1].Next);
    }

    /// <summary>The type of a cell's contents, as its accessors name it: <c>FSharpRef</c>'s own generic parameter.</summary>
    private static GenericParameter Contents(TypeReference cell)
    {
        if (cell.GenericParameters.Count == 0)
        {
            cell.GenericParameters.Add(new GenericParameter("T", cell));
        }
        return cell.GenericParameters[0];
    }

    /// <summary><paramref name="cell"/>'s <c>get_contents</c>, imported into <paramref name="module"/>.</summary>
    private static MethodReference Getter(ModuleDefinition module, GenericInstanceType cell, GenericParameter contents) =>
        module.ImportReference(new MethodReference("get_contents", contents, cell) { HasThis = true });

    /// <summary><paramref name="cell"/>'s <c>set_contents</c>, imported into <paramref name="module"/>.</summary>
    private static MethodReference Setter(ModuleDefinition module, GenericInstanceType cell, GenericParameter contents)
    {
        var setter = new MethodReference("set_contents", module.TypeSystem.Void, cell) { HasThis = true };
        setter.Parameters.Add(new ParameterDefinition(contents));
        return module.ImportReference(setter);
    }
}
