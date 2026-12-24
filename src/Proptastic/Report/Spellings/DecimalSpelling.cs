using System.Globalization;

namespace Proptastic.Report.Spellings;

/// <summary>A <c>decimal</c> with its places, <c>1.50</c>, and written as C#'s literal, which keeps them: <c>1.50m</c>.</summary>
internal sealed class DecimalSpelling : Spelling<decimal>
{
    protected override Spelled Of(decimal value) => new Text(value.ToString(CultureInfo.InvariantCulture));

    protected override Spelled Written(decimal value) => new Text(value.ToString(CultureInfo.InvariantCulture) + "m");
}
