using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Proptastic.Running;

/// <summary>
/// Which test a property is: the class it runs in, <paramref name="Type"/>, and its method's name,
/// <paramref name="Method"/>. Its id is <c>Namespace.Class#Method</c>, as Java's is
/// <c>class#signature</c>: what <c>proptastic run --only</c> takes, apart from the random stream,
/// which is keyed on the method's name alone, so a renamed copy of a test draws the same.
/// </summary>
internal sealed record Identity(Type Type, string Method)
{
    /// <summary>The characters a C# id never has, as a Java id's signature does: what tells them apart.</summary>
    private static readonly char[] JavaOnly = [' ', ',', '(', ')'];

    /// <summary>
    /// The test's id: <c>Bank.AccountTests#A_transfer_keeps_the_total</c>, a nested class's name
    /// after a <c>+</c>, a generic class's type arguments in brackets, <c>Bank.Box`1[Int32]#Keeps</c>.
    /// A space, comma or parenthesis, which only another language's names could hold, is a <c>_</c>.
    /// </summary>
    internal string Id => Plain($"{Spelled(Type, full: true)}#{Method}");

    /// <summary>The test's class as the manifest's <c>class</c> names it: the id's part before its <c>#</c>, <c>Bank.Box`1[Int32]</c>.</summary>
    internal string ClassName => Plain(Spelled(Type, full: true));

    /// <summary>The test's class without its namespace, the outermost first, as an event's <c>property</c> names it (decision 180): <c>AccountTests+Transfers</c>, <c>Box`1[Int32]</c>.</summary>
    internal string Class => Type.Namespace is { Length: > 0 } space ? ClassName[(space.Length + 1)..] : ClassName;

    /// <summary>The property as an event names it: <c>AccountTests#A_transfer_keeps_the_total</c>.</summary>
    internal string Named => $"{Class}#{Method}";

    /// <summary>
    /// The name the test's framework shows it by, where the code gives one (decision 180): xUnit's
    /// <c>[Fact(DisplayName = "…")]</c> or <c>[Theory(…)]</c>, MSTest's
    /// <c>[TestMethod(DisplayName = "…")]</c>, NUnit's <c>[Test(Description = "…")]</c>, each read
    /// by its attribute's name, so proptastic needs none of them; null where there's none, or it's
    /// blank.
    /// </summary>
    internal string? DisplayName =>
        Type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
            .Where(candidate => candidate.Name == Method)
            .SelectMany(candidate => candidate.GetCustomAttributes(inherit: true))
            .Select(Shown)
            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));

    /// <summary>The name <paramref name="attribute"/> gives a test to be shown by, where it's one that does.</summary>
    private static string? Shown(object attribute) =>
        (Frameworks.TryGetValue(attribute.GetType().Name, out var property) || Frameworks.TryGetValue(attribute.GetType().BaseType?.Name ?? "", out property))
            ? attribute.GetType().GetProperty(property)?.GetValue(attribute) as string
            : null;

    /// <summary>Each test attribute that gives a name to be shown by, and its property that holds it.</summary>
    private static readonly Dictionary<string, string> Frameworks = new(StringComparer.Ordinal)
    {
        ["FactAttribute"] = "DisplayName",
        ["TheoryAttribute"] = "DisplayName",
        ["TestMethodAttribute"] = "DisplayName",
        ["DataTestMethodAttribute"] = "DisplayName",
        ["TestAttribute"] = "Description",
    };

    /// <summary>
    /// The method's full name as test filters take it: <c>Bank.AccountTests.A_transfer_keeps_the_total</c>,
    /// a generic class's as NUnit names it, <c>Bank.Box&lt;Int32&gt;.Keeps</c>.
    /// </summary>
    internal string FullName => $"{Filtered(Type, full: true)}.{Method}";

    /// <summary>
    /// The test calling into proptastic now, named <paramref name="method"/>: the class it runs in,
    /// as its test framework says (<see cref="TestClasses"/>), where that's the class the stack
    /// gives or made from it. The stack's is the first frame outside proptastic, a lambda's, a
    /// local function's or an async method's taken back to the class it's written in. Null where
    /// the stack has no such frame.
    /// </summary>
    internal static Identity? Of(string method)
    {
        var caller = new StackTrace(false).GetFrames()
            .Select(frame => frame.GetMethod()?.DeclaringType)
            .FirstOrDefault(type => type is not null && !Library(type.Assembly));
        return Written(caller) is { } type ? new Identity(TestClasses.Of(type), method) : null;
    }

    /// <summary>The library's own assemblies: itself and the packages that give it another language's words, which a test calls through.</summary>
    internal static bool Library(Assembly assembly) =>
        assembly == typeof(Identity).Assembly || assembly.GetName().Name == "Proptastic.FSharp";

    /// <summary>
    /// The class <paramref name="type"/> is written in: itself, or for a type the compiler made, the
    /// one it's made in: C#'s are marked so, and F#'s closures have an <c>@</c> in their name.
    /// </summary>
    private static Type? Written(Type? type)
    {
        while (type is not null && (type.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.Name.Contains('@', StringComparison.Ordinal)) && type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }
        return type;
    }

    /// <summary>
    /// <paramref name="type"/> as an id spells it: its name, with its namespace where
    /// <paramref name="full"/>, then a generic's type arguments' short names in brackets, split by
    /// <c>;</c>, <c>Pair`2[Int32;List`1[String]]</c>; an array's element, then <c>[]</c> with a
    /// <c>;</c> for each rank past one.
    /// </summary>
    private static string Spelled(Type type, bool full)
    {
        if (type.IsArray && type.GetElementType() is { } element)
        {
            return Spelled(element, full) + "[" + new string(';', type.GetArrayRank() - 1) + "]";
        }
        if (!type.IsConstructedGenericType)
        {
            return Name(type, full);
        }
        var arguments = type.GenericTypeArguments.Select(argument => Spelled(argument, full: false));
        return Name(type.GetGenericTypeDefinition(), full) + "[" + string.Join(';', arguments) + "]";
    }

    /// <summary>
    /// <paramref name="type"/> as NUnit names a test's class for a filter: its full name, a
    /// generic's without its arity and with its type arguments' short names,
    /// <c>Bank.Pair&lt;Int32,List&lt;String&gt;&gt;</c>.
    /// </summary>
    private static string Filtered(Type type, bool full)
    {
        if (!type.IsConstructedGenericType)
        {
            return Name(type, full);
        }
        var name = Name(type.GetGenericTypeDefinition(), full);
        var arguments = type.GenericTypeArguments.Select(argument => Filtered(argument, full: false));
        return name[..name.LastIndexOf('`')] + "<" + string.Join(',', arguments) + ">";
    }

    /// <summary><paramref name="text"/> with each space, comma or parenthesis as a <c>_</c>.</summary>
    private static string Plain(string text) => string.Join('_', text.Split(JavaOnly));

    private static string Name(Type type, bool full) => full ? type.FullName ?? type.Name : type.Name;
}
