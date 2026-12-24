using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Proptastic.Tests.Docs;

/// <summary>
/// The API reference shows each public declaration's doc comment, and a reader can't look up a
/// contract number in it: a decision or an edition's difference. So a public declaration's doc
/// comment says what was decided, and the number stays on code the reference doesn't show.
/// </summary>
public partial class DocCommentsTests
{
    [Fact]
    public void No_public_doc_comment_cites_the_contract_by_number()
    {
        var citing = PublicDocComments()
            .Where(comment => ContractNumber().IsMatch(comment.Text))
            .Select(comment => $"{comment.Id}: {ContractNumber().Match(comment.Text).Value}")
            .ToList();
        Assert.Empty(citing);
    }

    [Fact]
    public void Every_exported_type_has_a_doc_comment_read_here()
    {
        var documented = PublicDocComments().Select(comment => comment.Id).ToHashSet();
        var missing = Exported().Keys.Where(name => !documented.Contains("T:" + name)).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void A_number_is_found_wherever_a_comment_says_one()
    {
        Assert.Matches(ContractNumber(), "as decided (decision 12).");
        Assert.Matches(ContractNumber(), "decisions 60 and 197");
        Assert.Matches(ContractNumber(), "registered as N2");
        Assert.DoesNotMatch(ContractNumber(), "UTF-8, U+0085 and 64-bit choices");
    }

    private sealed record DocComment(string Id, string Text);

    private static IEnumerable<DocComment> PublicDocComments()
    {
        var exported = Exported();
        return XDocument
            .Load(Path.ChangeExtension(typeof(Properties).Assembly.Location, ".xml"))
            .Descendants("member")
            .Select(member => new DocComment((string)member.Attribute("name")!, member.Value))
            .Where(comment => IsPublic(comment.Id, exported));
    }

    /// <summary>The assembly's exported types, by the name a doc comment's id gives them.</summary>
    private static Dictionary<string, Type> Exported() =>
        typeof(Properties)
            .Assembly.GetExportedTypes()
            .ToDictionary(type => type.FullName!.Replace('+', '.'), type => type);

    /// <summary>
    /// Whether the doc comment <paramref name="id"/> names is on an exported type, or on a member
    /// of one that a caller sees: public or protected, an overload of the name counted as public.
    /// </summary>
    private static bool IsPublic(string id, Dictionary<string, Type> exported)
    {
        var path = id[2..].Split('(')[0];
        if (id.StartsWith("T:", StringComparison.Ordinal))
        {
            return exported.ContainsKey(path);
        }
        var dot = path.LastIndexOf('.');
        return dot > 0
            && exported.TryGetValue(path[..dot], out var type)
            && Seen(type, path[(dot + 1)..].Split("``")[0]);
    }

    private static bool Seen(Type type, string name)
    {
        if (name.Contains('#', StringComparison.Ordinal) && name != "#ctor")
        {
            return true;
        }
        const BindingFlags Declared =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.DeclaredOnly;
        var wanted = name == "#ctor" ? ".ctor" : name;
        return type.GetMembers(Declared)
            .Where(member => member.Name == wanted)
            .Any(Visible);
    }

    private static bool Visible(MemberInfo member) =>
        member switch
        {
            MethodBase method => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly,
            FieldInfo field => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly,
            PropertyInfo property => property.GetAccessors(nonPublic: true).Any(Visible),
            EventInfo @event => @event.AddMethod is { } add && Visible(add),
            Type nested => nested.IsNestedPublic || nested.IsNestedFamily,
            _ => false,
        };

    [GeneratedRegex(@"\bdecisions? \d+|\b[ENRSCD]\d{1,3}\b")]
    private static partial Regex ContractNumber();
}
