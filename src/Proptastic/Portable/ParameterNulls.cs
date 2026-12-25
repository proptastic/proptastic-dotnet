using System;
using System.Linq;
using System.Reflection;

namespace Proptastic;

/// <summary>
/// Whether a parameter, property or field takes null, for .NET Standard 2.1, which has no NullabilityInfoContext:
/// the compiler's own marks read as it writes them, the parameter's <c>[Nullable]</c>, else the
/// nearest <c>[NullableContext]</c> around it, 2 meaning it may be null, and <c>[AllowNull]</c>.
/// </summary>
internal static class ParameterNulls
{
    private const byte Annotated = 2;

    /// <summary>Whether <paramref name="parameter"/>, of a reference type, is annotated to take null.</summary>
    internal static bool MayBeNull(ParameterInfo parameter) => MayBeNull(parameter.GetCustomAttributesData(), parameter.Member);

    /// <summary>Whether <paramref name="member"/>, a property or field of a reference type, is annotated to take null.</summary>
    internal static bool MayBeNull(MemberInfo member) => MayBeNull(member.GetCustomAttributesData(), member.DeclaringType);

    /// <summary>Whether what carries <paramref name="own"/> is annotated to take null: by its own marks, else by those of the nearest of <paramref name="around"/> and what holds it.</summary>
    private static bool MayBeNull(System.Collections.Generic.IList<CustomAttributeData> own, MemberInfo? around)
    {
        if (Marked(own, "System.Diagnostics.CodeAnalysis.AllowNullAttribute") is not null)
        {
            return true;
        }
        if (Flag(own, "NullableAttribute") is { } flag)
        {
            return flag == Annotated;
        }
        for (; around is not null; around = around.DeclaringType)
        {
            if (Flag(around.GetCustomAttributesData(), "NullableContextAttribute") is { } context)
            {
                return context == Annotated;
            }
        }
        return false;
    }

    /// <summary>The first byte the compiler's attribute named <paramref name="name"/> holds, where it's there.</summary>
    private static byte? Flag(System.Collections.Generic.IList<CustomAttributeData> attributes, string name) =>
        Marked(attributes, "System.Runtime.CompilerServices." + name)?.ConstructorArguments.FirstOrDefault() switch
        {
            { Value: byte flag } => flag,
            { Value: System.Collections.ObjectModel.ReadOnlyCollection<CustomAttributeTypedArgument> flags } when flags.Count > 0 => (byte)flags[0].Value!,
            _ => null,
        };

    private static CustomAttributeData? Marked(System.Collections.Generic.IList<CustomAttributeData> attributes, string fullName) =>
        attributes.FirstOrDefault(data => data.AttributeType.FullName == fullName);
}
