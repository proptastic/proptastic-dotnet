using System.Net;

namespace Proptastic.Report.Spellings;

/// <summary>
/// An <see cref="IPAddress"/> as its text, <c>192.168.0.1</c> or <c>2001:db8::1</c>, as Rust shows
/// one, and written as it parses, <c>IPAddress.Parse("192.168.0.1")</c>, as an address has no
/// literal.
/// </summary>
internal sealed class IpAddressSpelling : Spelling<IPAddress>
{
    protected override Spelled Of(IPAddress value) => new Text(value.ToString());

    protected override Spelled Written(IPAddress value) => new Text($"IPAddress.Parse(\"{value}\")");
}
