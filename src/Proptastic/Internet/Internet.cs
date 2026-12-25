using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using static Proptastic.Properties;

namespace Proptastic;

/// <summary>
/// The internet module: IP addresses, host names, emails and URLs. Each is drawn by construction in
/// the profile its word names, so every value, and every value a failure shrinks to, is in it.
/// <c>using static Proptastic.Internet;</c> brings the words in. They are provisional: a profile may
/// change in a minor release.
/// </summary>
/// <example>
/// <code language="csharp">
/// ForAll(Emails()).Check(email => Assert.True(email.Length &lt;= 254));
/// </code>
/// </example>
public static class Internet
{
    /// <summary>The top-level domains <see cref="Domains()"/> draws under: common ones, and the reserved one.</summary>
    internal static readonly string[] TopLevel = ["com", "org", "net", "io", "dev", "example"];

    /// <summary>A host name's label: letters, digits and hyphens, 1 to 63, no hyphen at either end.</summary>
    internal const string LabelRegex = "[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?";

    /// <summary>The most characters a host name has, without its trailing dot.</summary>
    internal const int MostHost = 253;

    /// <summary>An email's local part: RFC 5322's dot-atom, up to three atoms of up to 16 characters.</summary>
    internal const string LocalRegex = @"[a-z0-9!#$%&'*+/=?^_`{|}~-]{1,16}(\.[a-z0-9!#$%&'*+/=?^_`{|}~-]{1,16}){0,2}";

    /// <summary>The most characters an email has, as a forward or reverse path allows.</summary>
    internal const int MostEmail = 254;

    /// <summary>A URL's path segment: unreserved and sub-delimiters, <c>:</c> and <c>@</c>, never <c>.</c> or <c>..</c>.</summary>
    internal const string SegmentRegex = "[A-Za-z0-9_~!$&'()*+,;=:@-][A-Za-z0-9._~!$&'()*+,;=:@-]{0,11}";

    /// <summary>A URL's query: as a segment's characters, <c>/</c> and <c>?</c>, but <c>'</c>, which a parser escapes.</summary>
    internal const string QueryRegex = "[A-Za-z0-9._~!$&()*+,;=:@/?-]{0,16}";

    /// <summary>A URL's fragment: as a query's, and <c>'</c>.</summary>
    internal const string FragmentRegex = "[A-Za-z0-9._~!$&'()*+,;=:@/?-]{0,16}";

    /// <summary>
    /// IP addresses, <see cref="IPAddress"/>es: version 4 first, then version 6, each address's
    /// parts drawn as numbers. Edges include loopback, the private, link-local, shared and multicast
    /// ranges, the documentation range and an IPv4-mapped address, kept as version 6. A
    /// counterexample shrinks toward <c>0.0.0.0</c>, and is pinned as <c>IPAddress.Parse("0.0.0.0")</c>.
    /// </summary>
    /// <example>
    /// <code language="csharp">
    /// ForAll(IpAddresses()).Check(address => Assert.Equal(address, IPAddress.Parse(address.ToString())));
    /// </code>
    /// </example>
    /// <returns>The addresses.</returns>
    public static Domain<IPAddress> IpAddresses()
    {
        var part = Integers().AtLeast(0).AtMost(255).AsPart();
        var group = Integers().AtLeast(0).AtMost(65_535).AsPart();
        var fours = Domain(source =>
        {
            var address = new byte[4];
            for (var i = 0; i < address.Length; i++)
            {
                address[i] = (byte)source.Draw(part);
            }
            return new IPAddress(address);
        });
        var sixes = Domain(source =>
        {
            var address = new byte[16];
            for (var i = 0; i < address.Length; i += 2)
            {
                var drawn = source.Draw(group);
                address[i] = (byte)(drawn >> 8);
                address[i + 1] = (byte)drawn;
            }
            return new IPAddress(address);
        });
        return OneOf(fours, sixes).Edges(IpEdges.All);
    }

    /// <summary>
    /// Host names, RFC 1123's: one to three labels of letters, digits and hyphens, then a top-level
    /// domain, <c>com</c>, <c>org</c>, <c>net</c>, <c>io</c>, <c>dev</c> or the reserved
    /// <c>example</c>, at most 253 characters, lower case. Edges include a 63-character label, a
    /// label of digits only and an internationalized name's <c>xn--</c> form. A counterexample
    /// shrinks toward <c>"a.com"</c>. Where a namespace named <c>Domains</c> is in scope, a project's
    /// own folder say, C# finds the namespace first: <c>Internet.Domains()</c> always works.
    /// </summary>
    /// <example>
    /// <code language="csharp">
    /// ForAll(Domains()).Check(host => Assert.True(host.Length &lt;= 253));
    /// </code>
    /// </example>
    /// <returns>The host names.</returns>
    public static Domain<string> Domains() =>
        Domains(Elements(TopLevel)).Edges("0.com", "a-b.com", "xn--bcher-kva.example", new string('a', 63) + ".com", "a.b.c.org");

    /// <summary>
    /// Host names as <see cref="Domains()"/> draws them, under the top-level domains
    /// <paramref name="topLevel"/> draws, dropping leading labels to keep within 253 characters.
    /// </summary>
    /// <example>
    /// <code language="csharp">
    /// ForAll(Domains(Elements("test"))).Check(host => Assert.EndsWith(".test", host));
    /// </code>
    /// </example>
    /// <param name="topLevel">The top-level domains.</param>
    /// <returns>The host names.</returns>
    public static Domain<string> Domains(Domain<string> topLevel)
    {
        ArgumentNullException.ThrowIfNull(topLevel);
        var labels = Lists(Strings().Matching(LabelRegex)).OfSize(atMost: 3);
        return Domain(source =>
        {
            var drawn = new List<string>();
            foreach (var label in source.Draw(labels))
            {
                drawn.Add(Plain(label));
            }
            if (drawn.Count == 0)
            {
                drawn.Add("a");
            }
            drawn.Add(source.Draw(topLevel));
            return Within(drawn, MostHost);
        });
    }

    /// <summary>
    /// Email addresses that RFC 5322's dot-atom and HTML's valid email address both accept: a local
    /// part of letters, digits and <c>!#$%&amp;'*+/=?^_`{|}~-</c> in up to three atoms between
    /// dots, then <c>@</c> and a host name as <see cref="Domains()"/> draws it. No quoted local part,
    /// comment or address literal, which many validators refuse. At most 254 characters. A
    /// counterexample shrinks toward <c>"a@a.com"</c>.
    /// </summary>
    /// <example>
    /// <code language="csharp">
    /// ForAll(Emails()).Check(email => Assert.True(email.IndexOf('@') > 0));
    /// </code>
    /// </example>
    /// <returns>The email addresses.</returns>
    public static Domain<string> Emails() =>
        Emails(Domains()).Edges("a+tag@example.com", "first.last@example.com", "!#$%&'*+/=?^_`{|}~-@example.com", "0@a.io");

    /// <summary>
    /// Email addresses as <see cref="Emails()"/> draws them, at the hosts <paramref name="hosts"/>
    /// draws. A host too long to leave room for one character of local part loses leading labels,
    /// as <see cref="Domains(Domain{string})"/> drops them, so the email stays within 254 characters.
    /// </summary>
    /// <example>
    /// <code language="csharp">
    /// ForAll(Emails(Elements("example.com"))).Check(email => Assert.EndsWith("@example.com", email));
    /// </code>
    /// </example>
    /// <param name="hosts">The hosts.</param>
    /// <returns>The email addresses.</returns>
    public static Domain<string> Emails(Domain<string> hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        var local = Strings().Matching(LocalRegex);
        return Domain(source =>
        {
            var name = source.Draw(local);
            var host = HostWithinEmail(source.Draw(hosts));
            return LocalWithin(name, host) + "@" + host;
        });
    }

    /// <summary>
    /// Absolute <c>https</c> and <c>http</c> URLs in RFC 3986's form that a WHATWG URL parser leaves
    /// as they are: a host as <see cref="Domains()"/> draws it, a port only when it isn't the
    /// scheme's own, a path of up to three segments, never <c>.</c> or <c>..</c>, then an optional
    /// query and fragment. A counterexample shrinks toward <c>"https://a.com/"</c>.
    /// </summary>
    /// <example>
    /// <code language="csharp">
    /// ForAll(Urls()).Check(url => Assert.True(Uri.IsWellFormedUriString(url, UriKind.Absolute)));
    /// </code>
    /// </example>
    /// <returns>The URLs.</returns>
    public static Domain<string> Urls() => Urls(Domains());

    /// <summary>URLs as <see cref="Urls()"/> draws them, at the hosts <paramref name="hosts"/> draws.</summary>
    /// <example>
    /// <code language="csharp">
    /// ForAll(Urls(Elements("localhost"))).Check(url => Assert.Equal("localhost", new Uri(url).Host));
    /// </code>
    /// </example>
    /// <param name="hosts">The hosts.</param>
    /// <returns>The URLs.</returns>
    public static Domain<string> Urls(Domain<string> hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        var schemes = Elements("https", "http");
        var ports = Optionals(Integers().AtLeast(1).AtMost(65_534).AsPart());
        var path = Lists(Strings().Matching(SegmentRegex)).OfSize(atMost: 3);
        var query = Optionals(Strings().Matching(QueryRegex));
        var fragment = Optionals(Strings().Matching(FragmentRegex));
        return Domain(source =>
        {
            var scheme = source.Draw(schemes);
            var url = scheme + "://" + source.Draw(hosts);
            if (source.Draw(ports) is { } port)
            {
                url += ":" + OtherThanOwn(scheme, port).ToString(CultureInfo.InvariantCulture);
            }
            url += "/" + string.Join('/', source.Draw(path));
            if (source.Draw(query) is { } text)
            {
                url += "?" + text;
            }
            return source.Draw(fragment) is { } marked ? url + "#" + marked : url;
        });
    }

    /// <summary>
    /// <paramref name="label"/>, with the <c>xn--</c> that marks an internationalized name made
    /// <c>xa--</c>: a drawn label isn't one, and a parser checks a label that says it is.
    /// </summary>
    internal static string Plain(string label) => label.StartsWith("xn--", StringComparison.Ordinal) ? "xa" + label[2..] : label;

    /// <summary>
    /// <paramref name="labels"/> joined by dots, its leading labels dropped while it's longer than
    /// <paramref name="most"/> and more than one label stands before the top-level domain's.
    /// </summary>
    internal static string Within(List<string> labels, int most)
    {
        var kept = new List<string>(labels);
        while (string.Join('.', kept).Length > most && kept.Count > 2)
        {
            kept.RemoveAt(0);
        }
        return string.Join('.', kept);
    }

    /// <summary>
    /// <paramref name="host"/>, its leading labels dropped as <see cref="Domains(Domain{string})"/>
    /// drops them, until an email at it has room for <c>@</c> and one character of local part.
    /// </summary>
    internal static string HostWithinEmail(string host) => Within([.. host.Split('.')], MostEmail - 2);

    /// <summary>
    /// As much of <paramref name="local"/> as leaves room for <c>@</c> and <paramref name="host"/>
    /// in an email, but at least its first character, and never ending in a dot, which ends no
    /// dot-atom.
    /// </summary>
    internal static string LocalWithin(string local, string host)
    {
        var room = Math.Max(1, MostEmail - 1 - host.Length);
        return local[..Math.Min(room, local.Length)].TrimEnd('.');
    }

    /// <summary>
    /// <paramref name="port"/>, one of 1 to 65534, made one of 1 to 65535 other than
    /// <paramref name="scheme"/>'s own: those from the scheme's own on move up by one.
    /// </summary>
    internal static int OtherThanOwn(string scheme, int port)
    {
        var own = scheme == "https" ? 443 : 80;
        return port >= own ? port + 1 : port;
    }
}
