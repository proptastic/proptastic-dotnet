using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

namespace Proptastic.Cover;

/// <summary>
/// Adds coverage probes to one assembly's IL, as decision 66 has them: a call to
/// <c>Proptastic.Search.Probes.Hit(id)</c> at each method's entry, at each place a branch, a
/// <c>switch</c> or a <c>leave</c> can jump to, after each conditional branch where control falls
/// through, and at the start of each exception handler. A probe's id is a hash of its type, its
/// method and its place among the method's probes, never of the order anything loads, so it means
/// the same in every run. The assembly is marked with <c>ProbedAttribute</c> and how many probes it
/// has.
/// </summary>
internal sealed class Rewriter(ModuleDefinition library)
{
    /// <summary>The namespace of the library's types the rewritten code calls.</summary>
    private const string Search = "Proptastic.Search";

    private readonly MethodDefinition hit = library.GetType(Search, "Probes")?.Methods.SingleOrDefault(method => method.Name == "Hit")
        ?? throw new InvalidOperationException($"{library.FileName} has no {Search}.Probes.Hit: a Proptastic before fuzz counted coverage");

    private readonly MethodDefinition probed = library.GetType(Search, "ProbedAttribute")?.Methods.SingleOrDefault(method => method.IsConstructor)
        ?? throw new InvalidOperationException($"{library.FileName} has no {Search}.ProbedAttribute");

    /// <summary>
    /// Adds probes to every method of <paramref name="module"/> with a body: how many it added.
    /// A module already rewritten is left as it is, and counts none.
    /// </summary>
    internal int Rewrite(ModuleDefinition module)
    {
        if (module.Assembly.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == $"{Search}.ProbedAttribute"))
        {
            return 0;
        }
        var call = module.ImportReference(hit);
        var probes = 0;
        foreach (var method in module.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody))
        {
            probes += Probe(method, call);
        }
        var attribute = new CustomAttribute(module.ImportReference(probed));
        attribute.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.Int32, probes));
        module.Assembly.CustomAttributes.Add(attribute);
        return probes;
    }

    /// <summary>Adds a probe at each of <paramref name="method"/>'s places: how many.</summary>
    private static int Probe(MethodDefinition method, MethodReference call)
    {
        var body = method.Body;
        body.SimplifyMacros();
        var places = Places(body);
        var owner = $"{method.DeclaringType.FullName}::{method.Name}({string.Join(",", method.Parameters.Select(parameter => parameter.ParameterType.FullName))})";
        var index = 0;
        foreach (var place in places)
        {
            Before(body, place, Id(owner, index++), call);
        }
        body.OptimizeMacros();
        return places.Count;
    }

    /// <summary>
    /// The instructions a probe goes before, each once, in the method's order: the first, each a
    /// jump can land on, each after a conditional branch, and each handler's first.
    /// </summary>
    internal static List<Instruction> Places(MethodBody body)
    {
        var places = new HashSet<Instruction> { body.Instructions[0] };
        foreach (var instruction in body.Instructions)
        {
            switch (instruction.Operand)
            {
                case Instruction target:
                    places.Add(target);
                    break;
                case Instruction[] targets:
                    places.UnionWith(targets);
                    break;
                default:
                    break;
            }
            if (instruction.OpCode.FlowControl == FlowControl.Cond_Branch && instruction.Next is { } next)
            {
                places.Add(next);
            }
        }
        foreach (var handler in body.ExceptionHandlers)
        {
            places.Add(handler.HandlerStart);
            if (handler.FilterStart is { } filter)
            {
                places.Add(filter);
            }
        }
        return [.. body.Instructions.Where(places.Contains)];
    }

    /// <summary>
    /// A probe before <paramref name="place"/>, which every branch, handler and sequence point that
    /// named it then names: the instruction becomes the probe's first, and what it was follows the
    /// probe's call.
    /// </summary>
    private static void Before(MethodBody body, Instruction place, int id, MethodReference call)
    {
        var processor = body.GetILProcessor();
        var moved = processor.Create(OpCodes.Nop);
        moved.OpCode = place.OpCode;
        moved.Operand = place.Operand;
        place.OpCode = OpCodes.Ldc_I4;
        place.Operand = id;
        var hitting = processor.Create(OpCodes.Call, call);
        processor.InsertAfter(place, hitting);
        processor.InsertAfter(hitting, moved);
    }

    /// <summary>A probe's id: FNV-1a of its method's full name and its place among the method's probes.</summary>
    internal static int Id(string owner, int index)
    {
        var hash = 2166136261u;
        foreach (var octet in Encoding.UTF8.GetBytes($"{owner}#{index}"))
        {
            hash = (hash ^ octet) * 16777619u;
        }
        return (int)(hash & 0x7fffffff);
    }
}
