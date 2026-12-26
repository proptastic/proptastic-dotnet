using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Proptastic.Cover;

/// <summary>What IL leaves on the evaluation stack, read back from an instruction in a straight line: where a value it takes came from.</summary>
internal static class Stack
{
    /// <summary>
    /// The instruction that pushed the value <paramref name="depth"/> below the top of the stack
    /// as <paramref name="at"/> runs, found by walking back in a straight line; none where a jump,
    /// or an instruction whose effect on the stack isn't plain, comes first.
    /// </summary>
    internal static Instruction? Loader(Instruction at, int depth)
    {
        for (var before = at.Previous; before is not null; before = before.Previous)
        {
            if (before.OpCode.FlowControl is not (FlowControl.Next or FlowControl.Call) || Effect(before) is not var (pushes, pops))
            {
                return null;
            }
            if (depth < pushes)
            {
                return pushes == 1 ? before : null;
            }
            depth += pops - pushes;
        }
        return null;
    }

    /// <summary>The instruction that pushed the argument at <paramref name="index"/> of the call <paramref name="call"/>, its instance first where it has one.</summary>
    internal static Instruction? Argument(Instruction call, int index)
    {
        var called = (MethodReference)call.Operand;
        var count = called.Parameters.Count + (called.HasThis && call.OpCode.Code != Code.Newobj ? 1 : 0);
        return Loader(call, count - 1 - index);
    }

    /// <summary>How many values <paramref name="instruction"/> pushes and pops; none where it isn't plain.</summary>
    private static (int Pushes, int Pops)? Effect(Instruction instruction)
    {
        var opCode = instruction.OpCode;
        if (instruction.Operand is MethodReference called && opCode.Code is Code.Call or Code.Callvirt or Code.Newobj)
        {
            var newobj = opCode.Code == Code.Newobj;
            var pushes = newobj || called.ReturnType.MetadataType != MetadataType.Void ? 1 : 0;
            return (pushes, called.Parameters.Count + (called.HasThis && !newobj ? 1 : 0));
        }
        int? pushed = opCode.StackBehaviourPush switch
        {
            StackBehaviour.Push0 => 0,
            StackBehaviour.Push1_push1 => 2,
            StackBehaviour.Push1 or StackBehaviour.Pushi or StackBehaviour.Pushi8 or StackBehaviour.Pushr4 or StackBehaviour.Pushr8 or StackBehaviour.Pushref => 1,
            _ => null,
        };
        return pushed is { } count && Pops(opCode.StackBehaviourPop) is { } popped ? (count, popped) : null;
    }

    private static int? Pops(StackBehaviour pop) => pop switch
    {
        StackBehaviour.Pop0 => 0,
        StackBehaviour.Pop1 or StackBehaviour.Popi or StackBehaviour.Popref => 1,
        StackBehaviour.Pop1_pop1 or StackBehaviour.Popi_pop1 or StackBehaviour.Popi_popi or StackBehaviour.Popi_popi8
            or StackBehaviour.Popi_popr4 or StackBehaviour.Popi_popr8 or StackBehaviour.Popref_pop1 or StackBehaviour.Popref_popi => 2,
        StackBehaviour.Popi_popi_popi or StackBehaviour.Popref_popi_popi or StackBehaviour.Popref_popi_popi8 or StackBehaviour.Popref_popi_popr4
            or StackBehaviour.Popref_popi_popr8 or StackBehaviour.Popref_popi_popref => 3,
        _ => null,
    };
}
