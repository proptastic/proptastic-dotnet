using System.Globalization;
using System.Numerics;

namespace Proptastic.Report.Spellings;

/// <summary>A <c>BigInteger</c> in decimal, as it is, and written as C# parses one, <c>BigInteger.Parse("5")</c>, at any size.</summary>
internal sealed class BigIntegerSpelling : Spelling<BigInteger>
{
    protected override Spelled Of(BigInteger value) => new Text(value.ToString(CultureInfo.InvariantCulture));

    protected override Spelled Written(BigInteger value) => new Text($"BigInteger.Parse(\"{value.ToString(CultureInfo.InvariantCulture)}\")");
}
