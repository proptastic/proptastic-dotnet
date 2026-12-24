using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Proptastic.Running;

/// <summary>
/// Which test a property is: its class, <paramref name="Type"/>, and its method's name,
/// <paramref name="Method"/>. Its id is <c>Namespace.Class#Method</c>, as Java's is
/// <c>class#signature</c>: what <c>proptastic run --only</c> takes, apart from the random stream,
/// which is keyed on the method's name alone, so a renamed copy of a test draws the same.
/// </summary>
internal sealed record Identity(Type Type, string Method)
{
    /// <summary>The test's id: <c>Bank.AccountTests#A_transfer_keeps_the_total</c>, a nested class's name after a <c>+</c>.</summary>
    internal string Id => $"{Type.FullName}#{Method}";

    /// <summary>The test's class without its namespace, the outermost first, as an event's <c>property</c> names it (decision 180): <c>AccountTests+Transfers</c>.</summary>
    internal string Class => Type.Namespace is { Length: > 0 } space ? Type.FullName![(space.Length + 1)..] : Type.FullName!;

    /// <summary>The property as an event names it: <c>AccountTests#A_transfer_keeps_the_total</c>.</summary>
    internal string Named => $"{Class}#{Method}";

    /// <summary>The method's full name as test filters take it: <c>Bank.AccountTests.A_transfer_keeps_the_total</c>.</summary>
    internal string FullName => $"{Type.FullName}.{Method}";

    /// <summary>
    /// The test calling into proptastic now, named <paramref name="method"/>: its class from the
    /// stack, the first frame outside proptastic, a lambda's, a local function's or an async
    /// method's taken back to the class it's written in. From the stack, not a test framework's
    /// context, so it's the same under xUnit, NUnit, MSTest or none; null where the stack has no
    /// such frame.
    /// </summary>
    internal static Identity? Of(string method)
    {
        var library = typeof(Identity).Assembly;
        var caller = new StackTrace(false).GetFrames()
            .Select(frame => frame.GetMethod()?.DeclaringType)
            .FirstOrDefault(type => type is not null && type.Assembly != library);
        return Written(caller) is { } type ? new Identity(type, method) : null;
    }

    /// <summary>The class <paramref name="type"/> is written in: itself, or for a type the compiler made, the one it's made in.</summary>
    private static Type? Written(Type? type)
    {
        while (type is not null && type.IsDefined(typeof(CompilerGeneratedAttribute), false) && type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }
        return type;
    }
}
