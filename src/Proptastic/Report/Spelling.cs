using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Proptastic.Report;

/// <summary>
/// How a value of one type is printed and written, for a type <see cref="Shown"/> has no case of
/// its own for: each spelling in a file of its own, under <c>Report/Spellings</c>, found by its type, so a
/// new domain's values print without a change to <see cref="Shown"/>. A package of proptastic's
/// own, such as <c>Proptastic.Zones</c>, has its spellings found by its name, where the project
/// references it: before any of its code runs, so its values print as a test's own code makes them.
/// </summary>
internal abstract class Spelling
{
    private static readonly ThreadingLock Gate = new();

    /// <summary>proptastic's own packages, whose spellings are found where the project references one.</summary>
    private static readonly string[] Packages = ["Proptastic.Zones"];

    /// <summary>The spellings found in the library and each package it can load; null until asked for.</summary>
    private static volatile FrozenDictionary<Type, Spelling>? found;

    private static FrozenDictionary<Type, Spelling> ByType => found ?? Found();

    /// <summary>Every spelling the library has, by the type it prints.</summary>
    internal static IReadOnlyDictionary<Type, Spelling> All => ByType;

    /// <summary>The spelling for <paramref name="value"/>'s type, or the nearest type it derives from, or null.</summary>
    internal static Spelling? For(object value)
    {
        for (var type = value.GetType(); type is not null; type = type.BaseType)
        {
            if (ByType.TryGetValue(type, out var spelling))
            {
                return spelling;
            }
        }
        return null;
    }

    /// <summary>The type whose values this prints, and any type derived from it.</summary>
    internal abstract Type Type { get; }

    /// <summary><paramref name="value"/> as a failure prints it.</summary>
    internal abstract Spelled Of(object value);

    /// <summary><paramref name="value"/> as an event's values hold it: as a failure prints it unless said.</summary>
    internal abstract Spelled Decimal(object value);

    /// <summary><paramref name="value"/> as C# writes it, or null where it has no literal.</summary>
    internal abstract Spelled? Written(object value);

    private static FrozenDictionary<Type, Spelling> Found()
    {
        lock (Gate)
        {
            return found ??= Scanned().SelectMany(Concrete)
                // CreateInstance makes null only of a Nullable<T>, and a Spelling is a class
                .Select(type => (Spelling)Activator.CreateInstance(type, nonPublic: true)!)
                .ToFrozenDictionary(spelling => spelling.Type);
        }
    }

    /// <summary>The library's assembly, then each of its packages the project references.</summary>
    private static IEnumerable<Assembly> Scanned() => [typeof(Spelling).Assembly, .. Packages.SelectMany(Loaded)];

    /// <summary>The package <paramref name="name"/>, or none where the project doesn't reference it.</summary>
    private static IEnumerable<Assembly> Loaded(string name)
    {
        try
        {
            return [Assembly.Load(name)];
        }
        catch (FileNotFoundException)
        {
            return [];
        }
    }

    private static IEnumerable<Type> Concrete(Assembly assembly) =>
        assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(Spelling)) && !type.IsAbstract && !type.IsGenericTypeDefinition);
}

/// <summary>A spelling for the values of <typeparamref name="T"/>.</summary>
/// <typeparam name="T">The type it prints.</typeparam>
internal abstract class Spelling<T> : Spelling
    where T : notnull
{
    internal sealed override Type Type => typeof(T);

    internal sealed override Spelled Of(object value) => Of((T)value);

    internal sealed override Spelled Decimal(object value) => Decimal((T)value);

    internal sealed override Spelled? Written(object value) => Written((T)value);

    /// <summary><paramref name="value"/> as a failure prints it.</summary>
    protected abstract Spelled Of(T value);

    /// <summary><paramref name="value"/> as an event's values hold it.</summary>
    protected virtual Spelled Decimal(T value) => Of(value);

    /// <summary><paramref name="value"/> as C# writes it, or null where it has no literal.</summary>
    protected abstract Spelled? Written(T value);
}
