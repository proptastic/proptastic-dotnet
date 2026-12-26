using Proptastic.Evaluating;
using Proptastic.Evaluating.Lambda;
using Proptastic.Evaluating.SystemF;
using Xunit;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// "Evaluating Shrinking" (arXiv 2608.09935), as Rust's benchmark has it, task for task: how far
/// from the smallest failure shrinking ends, for each property and planted bug of its binary search
/// trees and red-black trees, drawn three ways, and its simply typed lambda calculus and System F
/// with subtyping, drawn two, all in C#. Every day a few tasks from one seed each, held to how many
/// end at a smallest failure today; <c>PROPTASTIC_CHALLENGE_SEEDS=20</c> measures them all, as
/// <c>just evaluating</c> does.
/// </summary>
public class EvaluatingShrinkingTests
{
    private static readonly Harness<TreeInput, TreeSearch, TreeWay> Bst = new(TreeProgram.Bst, CSharpTreeWays.For(TreeProgram.Bst));

    private static readonly Harness<TreeInput, TreeSearch, TreeWay> Rbt = new(TreeProgram.Rbt, CSharpTreeWays.For(TreeProgram.Rbt));

    private static readonly Harness<Evaluating.Lambda.Term, StlcSearch, TermWay> Lambda = new(Stlc.Program, CSharpTermWays.Ways);

    private static readonly Harness<Evaluating.SystemF.Term, FsubSearch, TermWay> SystemF = new(Fsub.Program, CSharpFsubWays.Ways);

    /// <summary>Holds that at least <paramref name="least"/> of the everyday tasks end at a smallest failure, as many as do today.</summary>
    private static void Reaches(int reached, int least) => Assert.True(reached >= least, $"{reached} of the tasks ended at a smallest failure, not {least}");

    [Fact]
    public void Search_trees_of_any_shape_shrink() => Reaches(Bst.Measure(TreeWay.Any), Measuring.Seeds is null ? 10 : 0);

    [Fact]
    public void Valid_search_trees_shrink() => Reaches(Bst.Measure(TreeWay.Valid), Measuring.Seeds is null ? 13 : 0);

    [Fact]
    public void Search_trees_built_by_inserts_shrink() => Reaches(Bst.Measure(TreeWay.Built), Measuring.Seeds is null ? 14 : 0);

    [Fact]
    public void Red_black_trees_of_any_shape_shrink() => Reaches(Rbt.Measure(TreeWay.Any), Measuring.Seeds is null ? 7 : 0);

    [Fact]
    public void Valid_red_black_trees_shrink() => Reaches(Rbt.Measure(TreeWay.Valid), Measuring.Seeds is null ? 8 : 0);

    [Fact]
    public void Red_black_trees_built_by_inserts_shrink() => Reaches(Rbt.Measure(TreeWay.Built), Measuring.Seeds is null ? 7 : 0);

    [Fact]
    public void Lambda_terms_of_any_shape_shrink() => Reaches(Lambda.Measure(TermWay.Any), Measuring.Seeds is null ? 13 : 0);

    [Fact]
    public void Well_typed_lambda_terms_shrink() => Reaches(Lambda.Measure(TermWay.Valid), Measuring.Seeds is null ? 12 : 0);

    /// <summary>Only measured, as hardly any term drawn by type has a type: a hundred thousand tries seldom find a failure, so every day it would shrink nothing.</summary>
    [Fact]
    public void System_f_terms_of_any_shape_shrink()
    {
        if (Measuring.Seeds is not null)
        {
            SystemF.Measure(TermWay.Any);
        }
    }

    [Fact]
    public void Well_typed_system_f_terms_shrink() => Reaches(SystemF.Measure(TermWay.Valid), Measuring.Seeds is null ? 6 : 0);
}
