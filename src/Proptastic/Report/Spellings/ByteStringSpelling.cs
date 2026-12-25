using System.Globalization;
using System.Linq;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A byte string in hex, two upper-case digits a byte, as a collection expression that a
/// <c>byte[]</c> takes where it's pasted: <c>[0xCA, 0xFE]</c>, and <c>[]</c> for none. The same on
/// the counterexample line and the pin line, as a byte string shows in hex in every edition.
/// </summary>
internal sealed class ByteStringSpelling : Spelling<byte[]>
{
    protected override Spelled Of(byte[] value) =>
        new Items("[", [.. value.Select(octet => new Text("0x" + octet.ToString("X2", CultureInfo.InvariantCulture)))], "]");

    protected override Spelled Written(byte[] value) => Of(value);
}
