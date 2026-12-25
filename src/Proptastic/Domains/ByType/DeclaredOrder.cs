using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Proptastic;

/// <summary>
/// A type's members in the order they're declared: a base type's before its derived type's, and
/// in each type its properties, then its fields, each as written. So a record's members are drawn
/// in the same order every run, and printed as they're drawn.
/// </summary>
internal static class DeclaredOrder
{
    /// <summary><paramref name="members"/> in the order they're declared.</summary>
    internal static IEnumerable<MemberInfo> Of(IEnumerable<MemberInfo> members) =>
        members.OrderBy(member => Depth(member.DeclaringType))
            .ThenBy(member => member is FieldInfo)
            .ThenBy(member => member.MetadataToken);

    /// <summary>How many types <paramref name="type"/> derives from.</summary>
    private static int Depth(Type? type)
    {
        var depth = 0;
        for (var above = type?.BaseType; above is not null; above = above.BaseType)
        {
            depth++;
        }
        return depth;
    }
}
