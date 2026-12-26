using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Proptastic.Shape;

/// <summary>
/// A limit's value, as the <c>.editorconfig</c> that holds a file sets it beside the rule:
/// <c>proptastic_shape.max_method_lines</c> or <c>proptastic_shape.max_parameters</c>.
/// </summary>
internal static class Limits
{
    /// <summary>The key a limit is set by, or what it is when no file sets it.</summary>
    internal static int Of(AnalyzerOptions options, SyntaxTree tree, string key, int otherwise) =>
        options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(key, out var value)
        && int.TryParse(value, out var limit)
            ? limit
            : otherwise;

    /// <summary>A setting's text, or empty when no file sets it.</summary>
    internal static string Text(AnalyzerOptions options, SyntaxTree tree, string key) =>
        options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(key, out var value)
            ? value
            : "";
}
