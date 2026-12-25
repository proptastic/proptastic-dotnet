using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace Proptastic.Cover;

/// <summary>
/// Compiles every method of rewritten assemblies, so IL the rewrite made invalid is found before a
/// search runs it: each loaded, with what it references, from its folder, in a load context of its
/// own that's let go after. A generic method or a method of a generic type is compiled over
/// <c>object</c> where its constraints let it be, and left out where they don't.
/// </summary>
internal static class Jit
{
    /// <summary>What wouldn't compile in the assemblies <paramref name="names"/> of <paramref name="folder"/>: each method and why.</summary>
    internal static List<string> Failures(string folder, IEnumerable<string> names)
    {
        var context = new Folder(folder);
        var failures = new List<string>();
        try
        {
            foreach (var name in names)
            {
                var assembly = context.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(folder, name + ".dll")));
                failures.AddRange(Types(assembly).SelectMany(Compiled));
            }
        }
        finally
        {
            context.Unload();
        }
        return failures;
    }

    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException partly)
        {
            return partly.Types.OfType<Type>();
        }
    }

    private static IEnumerable<string> Compiled(Type type)
    {
        var closed = type.IsGenericTypeDefinition ? Closed(type) : type;
        if (closed is null)
        {
            yield break;
        }
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var method in closed.GetMethods(all).Cast<MethodBase>().Concat(closed.GetConstructors(all)))
        {
            if (method.IsAbstract || method.GetMethodBody() is null)
            {
                continue;
            }
            if (Prepare(method) is { } why)
            {
                yield return $"{type.FullName}::{method.Name}: {why}";
            }
        }
    }

    /// <summary>Compiles <paramref name="method"/>: null, or why it wouldn't.</summary>
    private static string? Prepare(MethodBase method)
    {
        try
        {
            if (method.IsGenericMethodDefinition)
            {
                if (Closed((MethodInfo)method) is not { } closed)
                {
                    return null;
                }
                RuntimeHelpers.PrepareMethod(closed.MethodHandle);
                return null;
            }
            RuntimeHelpers.PrepareMethod(method.MethodHandle);
            return null;
        }
        catch (InvalidProgramException invalid)
        {
            return invalid.Message;
        }
        catch (BadImageFormatException bad)
        {
            return bad.Message;
        }
        catch (TypeLoadException unloadable)
        {
            return unloadable.Message;
        }
        catch (MissingMethodException missing)
        {
            return missing.Message;
        }
    }

    private static Type? Closed(Type type)
    {
        try
        {
            return type.MakeGenericType([.. type.GetGenericArguments().Select(_ => typeof(object))]);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static MethodInfo? Closed(MethodInfo method)
    {
        try
        {
            return method.MakeGenericMethod([.. method.GetGenericArguments().Select(_ => typeof(object))]);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Loads what an assembly references from its folder, else as the default context does.</summary>
    private sealed class Folder(string folder) : AssemblyLoadContext(isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName name)
        {
            var file = Path.GetFullPath(Path.Combine(folder, name.Name + ".dll"));
            return File.Exists(file) ? LoadFromAssemblyPath(file) : null;
        }
    }
}
