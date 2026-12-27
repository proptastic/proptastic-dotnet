using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Proptastic.Cover;

/// <summary>
/// Makes each comparison of the code under test keep what it compares with, for a search
/// (decision 71), by calls to the library's <c>Compares</c>:
/// <list type="bullet">
/// <item>a comparison of two ints or two longs, a branch or <c>ceq</c>, <c>clt</c> or <c>cgt</c>,
/// with a constant: the value compared and the constant, which <c>Compares</c> keeps alone, as the
/// input's own side changes from one input to the next;</item>
/// <item>one of two values the code worked out, where the IL says the second's type: both;</item>
/// <item>a string's <c>==</c>, <c>!=</c> and <c>Equals</c>: called through <c>Compares</c>, which
/// does the same and keeps the string compared with.</item>
/// </list>
/// The comparison itself is left as it was: the numbers' calls only look at its operands, put
/// before it, and the strings' do what the call they replace did.
/// </summary>
internal sealed class Comparisons
{
    private static readonly HashSet<Code> Compared =
    [
        Code.Beq, Code.Bne_Un, Code.Blt, Code.Blt_Un, Code.Ble, Code.Ble_Un, Code.Bgt, Code.Bgt_Un, Code.Bge, Code.Bge_Un,
        Code.Ceq, Code.Clt, Code.Clt_Un, Code.Cgt, Code.Cgt_Un,
    ];

    private readonly ModuleDefinition module;
    private readonly Dictionary<string, MethodReference> calls;

    internal Comparisons(ModuleDefinition module, TypeDefinition compares)
    {
        this.module = module;
        calls = compares.Methods.Where(method => method.IsPublic && method.IsStatic && method.Parameters.All(parameter => parameter.ParameterType.MetadataType != MetadataType.Object))
            .ToDictionary(method => method.Name, method => module.ImportReference(method));
    }

    /// <summary>Rewrites each comparison of <paramref name="method"/>, whose body is open: how many.</summary>
    internal int Rewrite(MethodDefinition method)
    {
        var body = method.Body;
        var rewritten = 0;
        foreach (var instruction in body.Instructions.ToList())
        {
            if (instruction.Previous?.OpCode.OpCodeType == OpCodeType.Prefix)
            {
                continue;
            }
            rewritten += Compared.Contains(instruction.OpCode.Code) ? Numbers(method, instruction)
                : Text(instruction) ? 1
                : 0;
        }
        return rewritten;
    }

    /// <summary>A comparison of numbers made to keep its operands: whether it was.</summary>
    private int Numbers(MethodDefinition method, Instruction comparison)
    {
        if (comparison.Previous is { } constant && constant.OpCode.Code is Code.Ldc_I4 or Code.Ldc_I8)
        {
            KeptWithConstant(method.Body, constant);
            return 1;
        }
        if (comparison.Previous is not { } second || Width(method, second) is not { } width)
        {
            return 0;
        }
        KeptWithOperand(method.Body, comparison, width);
        return 1;
    }

    /// <summary>A comparison with <paramref name="constant"/> made to keep its operand and the constant.</summary>
    private void KeptWithConstant(MethodBody body, Instruction constant)
    {
        var wide = constant.OpCode.Code == Code.Ldc_I8;
        // [x] becomes [x, x, k], the call takes x and k, and the constant pushed again leaves [x, k]
        Il.Before(body, constant, [
            Instruction.Create(OpCodes.Dup),
            Pushing(constant),
            Instruction.Create(OpCodes.Call, calls[wide ? "LcmpConstant" : "IcmpConstant"]),
        ]);
    }

    /// <summary><paramref name="comparison"/> of two operands <paramref name="width"/> bits wide made to keep both.</summary>
    private void KeptWithOperand(MethodBody body, Instruction comparison, int width)
    {
        // [a, b] becomes [a] with b put aside, [a, a, b] for the call, then [a, b] again
        var aside = Il.Local(body, width == 64 ? module.TypeSystem.Int64 : module.TypeSystem.Int32);
        Il.Before(body, comparison, [
            Instruction.Create(OpCodes.Stloc, aside),
            Instruction.Create(OpCodes.Dup),
            Instruction.Create(OpCodes.Ldloc, aside),
            Instruction.Create(OpCodes.Call, calls[width == 64 ? "Lcmp" : "Icmp"]),
            Instruction.Create(OpCodes.Ldloc, aside),
        ]);
    }

    private static Instruction Pushing(Instruction constant) =>
        constant.OpCode.Code == Code.Ldc_I8
            ? Instruction.Create(OpCodes.Ldc_I8, (long)constant.Operand)
            : Instruction.Create(OpCodes.Ldc_I4, (int)constant.Operand);

    /// <summary>A string's <c>==</c>, <c>!=</c> or <c>Equals</c> called through <c>Compares</c>: whether it was.</summary>
    private bool Text(Instruction instruction)
    {
        if (instruction.OpCode.Code is not (Code.Call or Code.Callvirt)
            || instruction.Operand is not MethodReference { DeclaringType.FullName: "System.String" } called
            || called.ReturnType.MetadataType != MetadataType.Boolean
            || !called.Parameters.All(parameter => parameter.ParameterType.MetadataType == MetadataType.String))
        {
            return false;
        }
        var instead = (called.Name, called.HasThis, called.Parameters.Count) switch
        {
            ("op_Equality", false, 2) or ("Equals", false, 2) => "Equality",
            ("op_Inequality", false, 2) => "Inequality",
            ("Equals", true, 1) => "Equals",
            _ => null,
        };
        if (instead is null)
        {
            return false;
        }
        (instruction.OpCode, instruction.Operand) = (OpCodes.Call, calls[instead]);
        return true;
    }

    /// <summary>
    /// How wide the int <paramref name="producer"/> pushes is, 32 or 64, where the IL says: a
    /// constant, a local, an argument, a field, a call's result, a conversion or an array's
    /// element, a byte's, a short's or a char's widened to 32 as the stack holds them; null for
    /// anything else, a value worked out on the stack among them.
    /// </summary>
    internal static int? Width(MethodDefinition method, Instruction producer) => producer.OpCode.Code switch
    {
        Code.Ldc_I4 or Code.Conv_I4 or Code.Conv_U4 or Code.Conv_Ovf_I4 or Code.Conv_Ovf_U4 or Code.Conv_Ovf_I4_Un
            or Code.Conv_Ovf_U4_Un or Code.Ldelem_I4 or Code.Ldelem_U4 or Code.Ldind_I4 or Code.Ldind_U4 => 32,
        Code.Conv_I1 or Code.Conv_U1 or Code.Conv_I2 or Code.Conv_U2 or Code.Conv_Ovf_I1 or Code.Conv_Ovf_U1 or Code.Conv_Ovf_I2
            or Code.Conv_Ovf_U2 or Code.Conv_Ovf_I1_Un or Code.Conv_Ovf_U1_Un or Code.Conv_Ovf_I2_Un or Code.Conv_Ovf_U2_Un
            or Code.Ldelem_I1 or Code.Ldelem_U1 or Code.Ldelem_I2 or Code.Ldelem_U2 or Code.Ldind_I1 or Code.Ldind_U1
            or Code.Ldind_I2 or Code.Ldind_U2 => 32,
        Code.Ldc_I8 or Code.Conv_I8 or Code.Conv_U8 or Code.Conv_Ovf_I8 or Code.Conv_Ovf_U8 or Code.Conv_Ovf_I8_Un
            or Code.Conv_Ovf_U8_Un or Code.Ldelem_I8 or Code.Ldind_I8 => 64,
        Code.Ldloc => Of(((VariableDefinition)producer.Operand).VariableType),
        Code.Ldarg when producer.Operand is ParameterDefinition parameter && parameter != method.Body.ThisParameter => Of(parameter.ParameterType),
        Code.Ldfld or Code.Ldsfld => Of(((FieldReference)producer.Operand).FieldType),
        Code.Call or Code.Callvirt => Of(((MethodReference)producer.Operand).ReturnType),
        _ => null,
    };

    /// <summary>How wide an int of <paramref name="type"/> is on the stack; null for any other type.</summary>
    private static int? Of(TypeReference? type) => type?.MetadataType switch
    {
        MetadataType.SByte or MetadataType.Byte or MetadataType.Int16 or MetadataType.UInt16 or MetadataType.Char
            or MetadataType.Int32 or MetadataType.UInt32 => 32,
        MetadataType.Int64 or MetadataType.UInt64 => 64,
        _ => null,
    };
}
