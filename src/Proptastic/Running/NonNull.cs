using System.Collections.Generic;

namespace Proptastic;

/// <summary>Items that may each be null, as a list of them where none is.</summary>
internal static class NonNull
{
    /// <summary>The items, in order, where every one is there; null where any is null.</summary>
    internal static List<T>? All<T>(IEnumerable<T?> items)
        where T : class
    {
        var all = new List<T>();
        foreach (var item in items)
        {
            if (item is null)
            {
                return null;
            }
            all.Add(item);
        }
        return all;
    }
}
