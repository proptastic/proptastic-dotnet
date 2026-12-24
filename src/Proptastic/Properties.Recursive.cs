using System;

namespace Proptastic;

// Values that hold values like themselves (decision 207).
public static partial class Properties
{
    /// <summary>
    /// Values that hold values like themselves: a value from <paramref name="leaf"/>, or from the
    /// domain <paramref name="inner"/> makes of the branches it's handed, such as
    /// <c>Recursive(Integers().Map(Expr.Num), inner =&gt; Domain(inner, inner, Expr.Add))</c>. A
    /// value goes on past a leaf three tries in four at the top, then one in two, one in four and one
    /// in eight a level down each; the fifth level is a leaf. Each branch is drawn in a span of its
    /// own, so a failure shrinks to a smaller shape that keeps the branches that matter.
    /// </summary>
    /// <typeparam name="T">What each value is.</typeparam>
    /// <param name="leaf">The values with no branches.</param>
    /// <param name="inner">The domain of a value made of branches, from the domain of each branch.</param>
    /// <returns>The domain.</returns>
    /// <example>
    /// <code>
    /// public abstract record Expr;
    /// public sealed record Num(int Value) : Expr;
    /// public sealed record Add(Expr Left, Expr Right) : Expr;
    ///
    /// static int Depth(Expr expr) =>
    ///     expr is Add add ? 1 + Math.Max(Depth(add.Left), Depth(add.Right)) : 0;
    /// var exprs = Recursive(
    ///     Integers().Map(n => (Expr)new Num(n)),
    ///     inner => Domain(inner, inner, (left, right) => (Expr)new Add(left, right)));
    /// ForAll(exprs).Check(expr => Assert.InRange(Depth(expr), 0, 5));
    /// </code>
    /// </example>
    public static Domain<T> Recursive<T>(Domain<T> leaf, Func<Domain<T>, Domain<T>> inner) => Recursion.Of(leaf, inner);

    /// <summary>
    /// Values whose branches are each told what they may be: <paramref name="branch"/> makes the
    /// domain of a value told <paramref name="top"/> first, and of each branch inside from what it
    /// tells it next, by the function it's handed, such as a balanced tree's height and keys. A
    /// rule that goes 100 branches deep is refused: draw a value with no branches once what it's
    /// told runs out.
    /// </summary>
    /// <typeparam name="TTold">What each branch is told.</typeparam>
    /// <typeparam name="T">What each value is.</typeparam>
    /// <param name="top">What the top is told.</param>
    /// <param name="branch">The domain of a value told something, from the domain of a branch told something else.</param>
    /// <returns>The domain.</returns>
    public static Domain<T> Recursive<TTold, T>(TTold top, Func<TTold, Func<TTold, Domain<T>>, Domain<T>> branch) =>
        Recursion.From(top, branch);
}
