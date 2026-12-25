using System.Linq;
using System.Reflection;

namespace Proptastic;

/// <summary>
/// C#'s <c>required</c> members, read from the compiler's marks by name: code built for .NET
/// Standard, as Unity's is, marks them with an attribute of its own, which isn't the runtime's
/// type, or proptastic's.
/// </summary>
internal static class RequiredMembers
{
    private const string Required = "System.Runtime.CompilerServices.RequiredMemberAttribute";

    private const string SetsRequired = "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute";

    /// <summary>Whether <paramref name="member"/> is a property or field marked <c>required</c>.</summary>
    internal static bool Is(MemberInfo member) => member is PropertyInfo or FieldInfo && Marked(member, Required);

    /// <summary>Whether <paramref name="constructor"/> says it sets every <c>required</c> member, with <c>[SetsRequiredMembers]</c>.</summary>
    internal static bool SetBy(ConstructorInfo constructor) => Marked(constructor, SetsRequired);

    private static bool Marked(MemberInfo member, string attribute) =>
        member.CustomAttributes.Any(data => data.AttributeType.FullName == attribute);
}
