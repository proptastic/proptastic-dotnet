using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A byte string in hex, two upper-case digits a byte, as a collection expression that a
/// <c>byte[]</c> takes where it's pasted: <c>[0xCA, 0xFE]</c>, and <c>[]</c> for none. The same on
/// the counterexample line and the pin line, as a byte string shows in hex in every edition, but
/// for a pin on .NET Standard 2.1, which Unity compiles as C# 9: <c>new byte[] { 0xCA, 0xFE }</c>.
/// </summary>
internal sealed class ByteStringSpelling : Spelling<byte[]>
{
    protected override Spelled Of(byte[] value) => new Items("[", Octets(value), "]");

    // a byte[] is always one C# 9 makes, so the initializer is never null
    protected override Spelled Written(byte[] value) => Initializers.Collection(typeof(byte[]), Octets(value))!;

    private static List<Spelled> Octets(byte[] value) =>
        [.. value.Select(octet => new Text("0x" + octet.ToString("X2", CultureInfo.InvariantCulture)))];
}
