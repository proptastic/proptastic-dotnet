// The recursive guide's expressions: a printer that drops the brackets a subtraction needs.
using System.Globalization;
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Nested;

// snippet: nested-expressions
public abstract record Expr;

public record Num(int Value) : Expr;

public record Minus(Expr Left, Expr Right) : Expr;
// end snippet

[FailsOnPurpose("recursive")]
public class ExpressionsTests
{
    // snippet: nested-print
    static string Print(Expr expr) =>
        expr is Minus minus
            ? Print(minus.Left) + " - " + Print(minus.Right)
            : ((Num)expr).Value.ToString(CultureInfo.InvariantCulture);
    // end snippet

    /// <summary>Reads what <c>Print</c> writes, from the left, as every calculator does.</summary>
    static Expr Parse(string text)
    {
        var last = text.LastIndexOf(" - ", StringComparison.Ordinal);
        return last < 0
            ? new Num(int.Parse(text, CultureInfo.InvariantCulture))
            : new Minus(Parse(text[..last]), Parse(text[(last + 3)..]));
    }

    // snippet: nested-drawn
    static readonly Domain<Expr> Leaf =
        Integers().AtLeast(0).AtMost(99).Map(Expr (value) => new Num(value));

    static readonly Domain<Expr> Expressions =
        Recursive(Leaf, inner =>
            Domain(inner, inner, Expr (left, right) => new Minus(left, right)));
    // end snippet

    // snippet: nested-reads-back
    [Fact]
    public void WhatIsPrintedReadsBack()
    {
        ForAll(Expressions).Check(expr => Assert.Equal(expr, Parse(Print(expr))));
    }
    // end snippet
}
