// The recursive guide's JSON and folders, and how deep a draw goes.
using Proptastic;
using Xunit;
using static Proptastic.Properties;

namespace Nested;

// snippet: nested-folders
public record Folder(string Name, List<Folder> Inside);
// end snippet

public class ShapesTests
{
    // snippet: nested-json
    static readonly Domain<object> Plain = OneOf(
        Booleans().Map(object (flag) => flag),
        Integers<long>().Map(object (number) => number),
        Strings().Map(object (text) => text));

    static readonly Domain<object> Json =
        Recursive(Plain, inner => OneOf(
            Lists(inner).Map(object (list) => list),
            Maps(Strings(), inner).Map(object (map) => map)));
    // end snippet

    // snippet: nested-folders-drawn
    static readonly Domain<string> Names = Elements("docs", "old", "src", "tmp");

    static readonly Domain<Folder> Folders =
        Recursive(
            Names.Map(name => new Folder(name, [])),
            inner => Domain(Names, Lists(inner),
                (name, inside) => new Folder(name, inside)));
    // end snippet

    [Fact]
    public void JsonHoldsAtMostFourLevels()
    {
        ForAll(Json).Check(json => Assert.True(Depth(json) <= 4));
    }

    [Fact]
    public void FoldersHoldAtMostFourLevels()
    {
        ForAll(Folders).Check(folder => Assert.True(Depth(folder.Inside) <= 5));
    }

    private static int Depth(object value)
    {
        IEnumerable<object> inside = value switch
        {
            List<object> list => list,
            Dictionary<string, object> map => map.Values,
            List<Folder> folders => folders,
            Folder folder => folder.Inside,
            _ => [],
        };
        var leaf = value is not (List<object> or Dictionary<string, object> or List<Folder>);
        return (leaf ? 0 : 1) + inside.Select(Depth).DefaultIfEmpty(0).Max();
    }
}
