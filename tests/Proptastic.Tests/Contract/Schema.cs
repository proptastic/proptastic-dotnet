using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Proptastic.Tests.Contract;

/// <summary>
/// A JSON Schema, draft 2020-12, as far as proptastic's own schemas use it: types, <c>const</c>,
/// <c>enum</c>, <c>pattern</c>, <c>required</c>, <c>properties</c>, <c>items</c>,
/// <c>additionalProperties</c>, bounds, <c>$ref</c> within the file, <c>oneOf</c>, <c>anyOf</c>,
/// and <c>allOf</c> of <c>if</c> and <c>then</c>. A keyword it doesn't know is a problem, so a
/// schema that grows one can't pass unchecked.
/// </summary>
internal sealed class Schema
{
    /// <summary>Keywords that say nothing a value must meet, or are checked by the keyword beside them.</summary>
    private static readonly HashSet<string> Notes = ["$schema", "$id", "title", "description", "$defs", "format", "if", "then"];

    private readonly JsonNode root;
    private readonly Dictionary<string, Func<JsonNode, JsonNode?, string, List<string>, string?>> keywords;

    internal Schema(JsonNode root)
    {
        this.root = root;
        keywords = new()
        {
            ["type"] = (said, value, _, _) => Typed(said, value),
            ["const"] = (said, value, _, _) => Constant(said, value),
            ["enum"] = (said, value, _, _) => OneOfValues(said, value),
            ["pattern"] = (said, value, _, _) => Pattern(said, value),
            ["required"] = (said, value, _, _) => Missing(said, value) is { } missing ? $"has no {missing}" : null,
            ["minimum"] = (said, value, _, _) => Beyond(Number(value) < (double)said, value, "is below", said),
            ["maximum"] = (said, value, _, _) => Beyond(Number(value) > (double)said, value, "is above", said),
            ["exclusiveMinimum"] = (said, value, _, _) => Beyond(Number(value) <= (double)said, value, "isn't above", said),
            ["properties"] = Properties,
            ["additionalProperties"] = Others,
            ["items"] = Items,
            ["$ref"] = (said, value, at, problems) => Checked(Resolve((string)said!), value, at, problems),
            ["oneOf"] = (said, value, _, _) => Matching(said, value) == 1 ? null : "isn't exactly one of oneOf",
            ["anyOf"] = (said, value, _, _) => Matching(said, value) > 0 ? null : "is none of anyOf",
            ["allOf"] = All,
        };
    }

    /// <summary>What's wrong with <paramref name="value"/> by this schema, each at its path; none when it's valid.</summary>
    internal List<string> Problems(JsonNode? value)
    {
        var problems = new List<string>();
        Checked(root, value, "$", problems);
        return problems;
    }

    private string? Checked(JsonNode schema, JsonNode? value, string at, List<string> problems)
    {
        foreach (var (keyword, said) in schema.AsObject().Where(entry => !Notes.Contains(entry.Key)))
        {
            var problem = keywords.TryGetValue(keyword, out var check)
                ? check(said!, value, at, problems)
                : $"the schema says {keyword}, which this doesn't check";
            if (problem is not null)
            {
                problems.Add($"{at}: {problem}");
            }
        }
        return null;
    }

    private string? Properties(JsonNode said, JsonNode? value, string at, List<string> problems)
    {
        if (value is JsonObject fields)
        {
            foreach (var (name, field) in said.AsObject().Where(entry => fields.ContainsKey(entry.Key)))
            {
                Checked(field!, fields[name], $"{at}.{name}", problems);
            }
        }
        return null;
    }

    private string? Others(JsonNode said, JsonNode? value, string at, List<string> problems)
    {
        foreach (var (name, field) in value as JsonObject ?? [])
        {
            Checked(said, field, $"{at}.{name}", problems);
        }
        return null;
    }

    private string? Items(JsonNode said, JsonNode? value, string at, List<string> problems)
    {
        var items = value as JsonArray ?? [];
        for (var place = 0; place < items.Count; place++)
        {
            Checked(said, items[place], $"{at}[{place}]", problems);
        }
        return null;
    }

    /// <summary>Each part of an <c>allOf</c>; a part with an <c>if</c> only where its value meets the <c>if</c>, and then its <c>then</c>.</summary>
    private string? All(JsonNode said, JsonNode? value, string at, List<string> problems)
    {
        foreach (var part in said.AsArray())
        {
            if (part!["if"] is not { } condition)
            {
                Checked(part, value, at, problems);
            }
            else if (Valid(condition, value))
            {
                Checked(part["then"]!, value, at, problems);
            }
        }
        return null;
    }

    private bool Valid(JsonNode schema, JsonNode? value)
    {
        var problems = new List<string>();
        Checked(schema, value, "$", problems);
        return problems.Count == 0;
    }

    private JsonNode Resolve(string reference) =>
        reference.StartsWith("#/", StringComparison.Ordinal)
            ? reference[2..].Split('/').Aggregate(root, (node, key) => node[key]!)
            : throw new InvalidOperationException($"{reference} is outside the file");

    private static string? Typed(JsonNode said, JsonNode? value)
    {
        var types = said is JsonArray many ? many.Select(type => (string)type!).ToList() : [(string)said!];
        var type = TypeOf(value);
        return types.Contains(type) || (type == "integer" && types.Contains("number")) ? null : $"is {type}, not {said.ToJsonString()}";
    }

    private static string? Constant(JsonNode said, JsonNode? value) =>
        JsonNode.DeepEquals(said, value) ? null : $"is {value?.ToJsonString()}, not {said.ToJsonString()}";

    private static string? OneOfValues(JsonNode said, JsonNode? value) =>
        said.AsArray().Any(choice => JsonNode.DeepEquals(choice, value)) ? null : $"{value?.ToJsonString()} is none of {said.ToJsonString()}";

    private static string? Pattern(JsonNode said, JsonNode? value) =>
        Text(value) is { } text && !Regex.IsMatch(text, (string)said!) ? $"{text} doesn't match {said}" : null;

    private static string? Beyond(bool beyond, JsonNode? value, string how, JsonNode said) =>
        beyond ? $"{value} {how} {said}" : null;

    private int Matching(JsonNode said, JsonNode? value) => said.AsArray().Count(choice => Valid(choice!, value));

    private static string? Missing(JsonNode said, JsonNode? value) =>
        value is JsonObject fields ? said.AsArray().Select(name => (string)name!).FirstOrDefault(name => !fields.ContainsKey(name)) : null;

    private static string TypeOf(JsonNode? value) => value?.GetValueKind() switch
    {
        null or JsonValueKind.Null => "null",
        JsonValueKind.Object => "object",
        JsonValueKind.Array => "array",
        JsonValueKind.String => "string",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        _ => Whole(value.ToJsonString()) ? "integer" : "number",
    };

    private static bool Whole(string number) => number.All(digit => char.IsAsciiDigit(digit) || digit == '-');

    private static string? Text(JsonNode? value) =>
        value is JsonValue text && text.GetValueKind() == JsonValueKind.String ? text.GetValue<string>() : null;

    private static double? Number(JsonNode? value) =>
        value is JsonValue number && number.GetValueKind() == JsonValueKind.Number ? number.GetValue<double>() : null;
}
