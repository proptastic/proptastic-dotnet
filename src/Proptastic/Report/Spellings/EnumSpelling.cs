using System;
using System.Globalization;
using System.Linq;

namespace Proptastic.Report.Spellings;

/// <summary>
/// An enum's value: shown by its name, <c>Red</c>, and pinned as C# writes it, <c>Color.Red</c>,
/// a flags value's names joined, <c>Color.Red | Color.Blue</c>, and one no name holds cast,
/// <c>(Color)5</c>.
/// </summary>
internal sealed class EnumSpelling : Spelling<Enum>
{
    protected override Spelled Of(Enum value) => new Text(value.ToString());

    protected override Spelled Written(Enum value)
    {
        var type = value.GetType();
        var named = value.ToString();
        if (named.Split(", ").All(name => Enum.IsDefined(type, name)))
        {
            return new Text(string.Join(" | ", named.Split(", ").Select(name => $"{type.Name}.{name}")));
        }
        return new Text($"({type.Name}){Convert.ToString(Convert.ChangeType(value, Enum.GetUnderlyingType(type), CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)}");
    }
}
