using System;
using System.Linq;
using System.Reflection;

namespace Proptastic.Running;

/// <summary>
/// The class of the test running now, as its framework says: xUnit v3's
/// <c>TestContext.Current.TestClass.Class</c> or NUnit's <c>TestContext.CurrentContext.Test.Type</c>,
/// read by reflection, so the library needs neither. That's the class a test runs in, where the
/// stack has only the class its method is written in: an inherited test's base class, or a generic
/// class's definition. MSTest has no current context to read, so there it's the stack's.
/// </summary>
internal static class TestClasses
{
    /// <summary>
    /// The class the test runs in, given <paramref name="written"/>, the class its method is written
    /// in: the framework's class where that's <paramref name="written"/> or made from it, else
    /// <paramref name="written"/>, as for a helper of another class the test calls.
    /// </summary>
    internal static Type Of(Type written) => Chosen(Running(), written);

    /// <summary>
    /// <paramref name="running"/> where it, or a class it derives from, is
    /// <paramref name="written"/> or a closed form of it; else <paramref name="written"/>.
    /// </summary>
    internal static Type Chosen(Type? running, Type written)
    {
        for (var type = running; type is not null; type = type.BaseType)
        {
            if (type == written || (type.IsGenericType && type.GetGenericTypeDefinition() == written))
            {
                return running!;
            }
        }
        return written;
    }

    /// <summary>The class of the test running now, as xUnit v3 or NUnit says; null under any other framework, or none.</summary>
    internal static Type? Running() =>
        Read("xunit.v3.core", "Xunit.TestContext", "Current", "TestClass", "Class")
        ?? Read("nunit.framework", "NUnit.Framework.TestContext", "CurrentContext", "Test", "Type");

    /// <summary>
    /// The type at the end of <paramref name="path"/>, read from the static property
    /// <paramref name="path"/>'s first of <paramref name="context"/> in the loaded assembly
    /// <paramref name="assembly"/>, then each property after it; null where any is missing.
    /// </summary>
    private static Type? Read(string assembly, string context, params string[] path)
    {
        var loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(each => each.GetName().Name == assembly);
        var current = loaded?.GetType(context)?.GetProperty(path[0], BindingFlags.Public | BindingFlags.Static);
        if (current is null)
        {
            return null;
        }
        try
        {
            var value = current.GetValue(null);
            foreach (var name in path[1..])
            {
                value = value?.GetType().GetProperty(name)?.GetValue(value);
            }
            return value as Type;
        }
        catch (TargetInvocationException)
        {
            return null;
        }
    }
}
