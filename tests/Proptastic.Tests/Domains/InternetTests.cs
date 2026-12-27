using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Internet;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Domains;

/// <summary>
/// Decision 94's internet module: every value each word draws is in its profile, a failure shrinks
/// to its simplest, and the same choices draw what Java's edition draws. Ported from Java's and
/// Rust's tests. Within this namespace <c>Domains</c> names the test folder, so the word is
/// written <c>Internet.Domains</c>.
/// </summary>
public class InternetTests
{
    /// <summary>A host name as RFC 1123 has it: labels of letters, digits and hyphens.</summary>
    private static readonly Regex Host = Whole($@"({LabelRegex}\.)+{LabelRegex}");

    /// <summary>RFC 5322's dot-atom, then a host name.</summary>
    private static readonly Regex Email = Whole(@"[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@" + $@"({LabelRegex}\.)+{LabelRegex}");

    /// <summary>HTML's valid email address, as the WHATWG standard writes its pattern.</summary>
    private static readonly Regex HtmlEmail = Whole(
        "[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*");

    private static Regex Whole(string pattern) => new($"^(?:{pattern})$", RegexOptions.CultureInvariant);

    private static List<T> Drawn<T>(Domain<T> domain) =>
        [.. Enumerable.Range(0, 2_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(domain))];

    /// <summary>The counterexample and the pin line of a property over <paramref name="domain"/> that fails on every value, each without its label.</summary>
    private static (string Counterexample, string Pin) Smallest<T>(Domain<T> domain)
    {
        using var own = OwnFoldersAttribute.Fresh();
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(domain).Seed(0x5eed).Check(value => Assert.Fail($"fails on {value}"))).Message;
        string After(string label) => failure.Split('\n').Single(line => line.Contains(label, StringComparison.Ordinal)).Split(label)[1];
        return (After("counterexample: "), After("pin it: "));
    }

    [Fact]
    public void The_words_top_level_domains_and_ip_edges_are_the_contracts()
    {
        var words = Section("words").AsArray().Where(word => (string?)word!["module"] == "internet")
            .Select(word => (string)word!["word"]!).Select(word => char.ToUpperInvariant(word[0]) + word[1..]);
        var methods = typeof(Internet).GetMethods().Where(method => method.IsStatic).Select(method => method.Name).Distinct();
        Assert.Equal(words.Order(StringComparer.Ordinal), methods.Order(StringComparer.Ordinal));
        Assert.Equal(TopLevel, Section("internet", "topLevel").AsArray().Select(each => (string)each!));
        Assert.Equal(Section("internet", "ipEdges").AsArray().Select(each => IPAddress.Parse((string)each!)), IpEdges.All);
        Assert.True(IpEdges.All[^1].IsIPv4MappedToIPv6, "the mapped one stays version 6");
    }

    [Fact]
    public void The_same_choices_draw_what_javas_edition_draws()
    {
        var domains = GoldenDomains();
        var compared = 0;
        foreach (var (group, choices, java) in Goldens("tests/Proptastic.Tests/Domains/internet-java-goldens.txt"))
        {
            var source = Source.Replay([.. choices[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
            Assert.Equal((group, choices, java), (group, choices, source.Draw(domains[group])));
            compared++;
        }
        Assert.Equal(200, compared);
    }

    /// <summary>The domain each group of Java's goldens draws from, by its name.</summary>
    private static Dictionary<string, Domain<string>> GoldenDomains() => new()
    {
        ["ipAddresses"] = IpAddresses().Map(address => Convert.ToHexStringLower(address.GetAddressBytes())),
        ["domains"] = Internet.Domains(),
        ["domains under"] = Internet.Domains(Elements("test", new string('a', 63))),
        ["emails"] = Emails(),
        ["emails at long hosts"] = Emails(Integers().AtLeast(193).AtMost(MostHost).Map(HostOf)),
        ["urls"] = Urls(),
    };

    /// <summary>Each golden of the file at <paramref name="path"/>: its group, the <c>== </c> line above it, its choices and what Java drew.</summary>
    private static IEnumerable<(string Group, string Choices, string Java)> Goldens(string path)
    {
        var group = "";
        foreach (var line in File.ReadAllLines(PathOf(path)))
        {
            if (line.StartsWith("== ", StringComparison.Ordinal))
            {
                group = line[3..];
            }
            else if (line.StartsWith('[') && line.Split("] => ", 2) is [var choices, var java])
            {
                yield return (group, choices, java);
            }
        }
    }

    [Fact]
    public void Ip_addresses_are_both_versions_and_shrink_to_zero()
    {
        var drawn = Drawn(IpAddresses());
        bool Plain(IPAddress address) => !IpEdges.All.Contains(address);
        Assert.Contains(drawn, address => address.AddressFamily == AddressFamily.InterNetwork && Plain(address));
        Assert.Contains(drawn, address => address.AddressFamily == AddressFamily.InterNetworkV6 && Plain(address));
        Assert.Contains(drawn, IPAddress.IsLoopback);
        Assert.Contains(drawn, address => address.IsIPv4MappedToIPv6);
        Assert.True(drawn.Count(address => !Plain(address)) > 2_000 / 16, "one try in 8 is an edge");
        Assert.Equal(("value = 0.0.0.0", ".Example(IPAddress.Parse(\"0.0.0.0\"))"), Smallest(IpAddresses()));
    }

    [Fact]
    public void Domains_are_host_names_within_their_length()
    {
        var drawn = Drawn(Internet.Domains());
        Assert.All(drawn, host => Assert.Matches(Host, host));
        Assert.All(drawn, host => Assert.InRange(host.Length, 1, MostHost));
        var marked = drawn.Where(host => host.Contains("xn--", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(marked);
        Assert.All(marked, host => Assert.Equal("xn--bcher-kva.example", host));
        Assert.Contains(drawn, host => host.Contains('-', StringComparison.Ordinal) && !host.Contains("xn--", StringComparison.Ordinal));
        Assert.Contains(drawn, host => host.Count(each => each == '.') == 3);
        Assert.Equal(TopLevel.Order(StringComparer.Ordinal), drawn.Select(host => host.Split('.')[^1]).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(("value = \"a.com\"", ".Example(\"a.com\")"), Smallest(Internet.Domains()));
    }

    [Fact]
    public void Domains_take_the_top_level_domains_given()
    {
        var longest = new string('a', 63);
        var drawn = Drawn(Internet.Domains(Elements("test", longest)));
        Assert.All(drawn, host => Assert.True(host.EndsWith(".test", StringComparison.Ordinal) || host.EndsWith(longest, StringComparison.Ordinal), host));
        Assert.All(drawn, host => Assert.InRange(host.Length, 1, MostHost));
        Assert.Contains(drawn, host => host.Split('.')[^2] != "a");
    }

    [Fact]
    public void A_drawn_label_never_says_it_is_internationalized()
    {
        Assert.Equal("xa--bcher-kva", Internet.Plain("xn--bcher-kva"));
        Assert.Equal("xn-a", Internet.Plain("xn-a"));
        Assert.Equal("axn--b", Internet.Plain("axn--b"));
    }

    private static List<string> Labels(params int[] lengths) =>
        [.. lengths.Select((length, place) => new string((char)('a' + place), length))];

    [Fact]
    public void A_host_drops_its_leading_labels_to_fit()
    {
        var fits = Within(Labels(63, 63, 63, 61), MostHost);
        Assert.Equal(MostHost, fits.Length);
        Assert.Equal(string.Join('.', Labels(63, 63, 63, 61)), fits);
        var over = Labels(63, 63, 63, 62);
        Assert.Equal(string.Join('.', over.Skip(1)), Within(over, MostHost));
        Assert.Equal(string.Join('.', Labels(1, 252)), Within(Labels(1, 252), MostHost));
    }

    [Fact]
    public void Emails_are_dot_atoms_that_html_accepts_too()
    {
        var drawn = Drawn(Emails());
        Assert.All(drawn, email => Assert.Matches(Email, email));
        Assert.All(drawn, email => Assert.Matches(HtmlEmail, email));
        Assert.All(drawn, email => Assert.InRange(email.Length, 1, MostEmail));
        Assert.All(drawn, email => Assert.InRange(email.IndexOf('@', StringComparison.Ordinal), 1, 64));
        Assert.Contains(drawn, email => email[..email.IndexOf('@', StringComparison.Ordinal)].Contains('.', StringComparison.Ordinal));
        Assert.Equal(("value = \"a@a.com\"", ".Example(\"a@a.com\")"), Smallest(Emails()));
    }

    [Fact]
    public void Emails_take_the_hosts_given()
    {
        Assert.All(Drawn(Emails(Elements("example.test"))), email => Assert.EndsWith("@example.test", email, StringComparison.Ordinal));
    }

    [Fact]
    public void A_local_part_leaves_room_for_its_host()
    {
        const string local = "abcdefghij.klmno";
        Assert.Equal(local, LocalWithin(local, "a.com"));
        Assert.Equal(local, LocalWithin(local, new string('a', MostEmail - 1 - local.Length)));
        Assert.Equal("abcdefghij.klmn", LocalWithin(local, new string('a', MostEmail - local.Length)));
        Assert.Equal("abcdefghij", LocalWithin(local, new string('a', MostEmail - 1 - 11)));
        Assert.Equal("a", LocalWithin(local, new string('a', MostEmail)));
    }

    [Fact]
    public void An_email_drops_a_hosts_leading_labels_to_fit()
    {
        var fits = string.Join('.', Labels(63, 63, 63, 60));
        Assert.Equal(MostEmail - 2, fits.Length);
        Assert.Equal(fits, HostWithinEmail(fits));
        var host = string.Join('.', Labels(63, 63, 63, 61));
        Assert.Equal(MostHost, host.Length);
        Assert.Equal(host[64..], HostWithinEmail(host));
        var two = new string('a', 200) + "." + new string('b', 60);
        Assert.Equal(two, HostWithinEmail(two));
    }

    /// <summary>
    /// A host of <paramref name="length"/> characters, from 193 to 253: three labels of 63, then a
    /// top-level domain of what's left, so an email at it has room for 61 to 0 characters of local part.
    /// </summary>
    private static string HostOf(int length) => string.Concat(Enumerable.Repeat(new string('a', 63) + ".", 3)) + new string('b', length - 192);

    [Fact]
    public void An_email_at_a_long_host_is_a_dot_atom_within_its_length()
    {
        var drawn = Drawn(Emails(Integers().AtLeast(193).AtMost(MostHost).Map(HostOf)));
        Assert.All(drawn, email => Assert.Matches(Email, email));
        Assert.All(drawn, email => Assert.Matches(HtmlEmail, email));
        Assert.All(drawn, email => Assert.InRange(email.Length, 1, MostEmail));
        Assert.Contains(drawn, email => email[..email.IndexOf('@', StringComparison.Ordinal)].Contains('.', StringComparison.Ordinal));
    }

    [Fact]
    public void Urls_are_as_a_parser_leaves_them()
    {
        var drawn = Drawn(Urls());
        foreach (var url in drawn)
        {
            var parsed = new Uri(url, UriKind.Absolute);
            Assert.True(parsed.Scheme is "https" or "http", url);
            Assert.Matches(Host, parsed.Host);
            Assert.DoesNotContain(url.Split('?', '#')[0].Split('/').Skip(3), segment => segment is "." or "..");
            Assert.NotEqual(parsed.Scheme == "https" ? 443 : 80, url.Split('/')[2].Contains(':', StringComparison.Ordinal) ? parsed.Port : -1);
            Assert.DoesNotContain('\'', parsed.Query);
        }
        Assert.All(drawn, url => Assert.True(Uri.IsWellFormedUriString(url, UriKind.Absolute), url));
        Assert.Contains(drawn, url => !new Uri(url).IsDefaultPort);
        Assert.Contains(drawn, url => new Uri(url).Fragment.Length > 1);
        Assert.Equal(("value = \"https://a.com/\"", ".Example(\"https://a.com/\")"), Smallest(Urls()));
    }

    [Fact]
    public void Urls_take_the_hosts_given()
    {
        Assert.All(Drawn(Urls(Elements("example.test"))), url => Assert.Equal("example.test", new Uri(url).Host));
    }

    [Theory]
    [InlineData("https", 442, 442)]
    [InlineData("https", 443, 444)]
    [InlineData("https", 80, 80)]
    [InlineData("http", 79, 79)]
    [InlineData("http", 80, 81)]
    [InlineData("http", 65_534, 65_535)]
    public void A_port_is_never_the_schemes_own(string scheme, int drawn, int port)
    {
        Assert.Equal(port, OtherThanOwn(scheme, drawn));
    }
}
