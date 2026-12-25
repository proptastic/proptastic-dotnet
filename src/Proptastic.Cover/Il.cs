using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Proptastic.Cover;

/// <summary>
/// Edits to a method's IL that leave every branch, handler and sequence point that named an
/// instruction naming it still: the core every rewrite here shares. Code put before an
/// instruction takes over its place, so a jump to it runs the code put there first.
/// </summary>
internal static class Il
{
    /// <summary>
    /// Puts <paramref name="inserted"/> before <paramref name="place"/>, in order: the first of
    /// them becomes <paramref name="place"/>, as it's what everything that named it names, and
    /// what <paramref name="place"/> was follows the last.
    /// </summary>
    internal static void Before(MethodBody body, Instruction place, IReadOnlyList<Instruction> inserted)
    {
        if (inserted.Count == 0)
        {
            return;
        }
        var processor = body.GetILProcessor();
        var moved = processor.Create(OpCodes.Nop);
        (moved.OpCode, moved.Operand) = (place.OpCode, place.Operand);
        (place.OpCode, place.Operand) = (inserted[0].OpCode, inserted[0].Operand);
        var last = place;
        for (var at = 1; at < inserted.Count; at++)
        {
            processor.InsertAfter(last, inserted[at]);
            last = inserted[at];
        }
        processor.InsertAfter(last, moved);
    }

    /// <summary>A new local of <paramref name="type"/> in <paramref name="body"/>.</summary>
    internal static VariableDefinition Local(MethodBody body, TypeReference type)
    {
        var local = new VariableDefinition(type);
        body.Variables.Add(local);
        body.InitLocals = true;
        return local;
    }

    /// <summary>
    /// <paramref name="method"/>'s instructions with a body to rewrite, its macros simplified, so a
    /// rewrite sees one form of each instruction and can put any instruction anywhere; and
    /// <see cref="Finish"/> after.
    /// </summary>
    internal static MethodBody Open(MethodDefinition method)
    {
        Mono.Cecil.Rocks.MethodBodyRocks.SimplifyMacros(method.Body);
        return method.Body;
    }

    /// <summary>The short forms back where they fit, after a rewrite.</summary>
    internal static void Finish(MethodBody body) => Mono.Cecil.Rocks.MethodBodyRocks.OptimizeMacros(body);
}
