using System.Collections.Generic;
using System.Linq;
using Proptastic.Evaluating;
using Proptastic.Evaluating.Lambda;
using Proptastic.Evaluating.SystemF;
using Xunit;
using FsubTerm = Proptastic.Evaluating.SystemF.Term;
using LambdaTerm = Proptastic.Evaluating.Lambda.Term;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// "Evaluating Shrinking"'s programs, held to the paper's answers as Rust's benchmark holds them:
/// each bug planted fails on the printed answer and on nothing smaller, the programs with no bug
/// never fail, and every answer can be drawn, so a miss is the shrinker's or the choices' order.
/// </summary>
public class EvaluatingProgramsTests
{
    private static readonly Harness<TreeInput, TreeSearch, TreeWay> Bst = new(TreeProgram.Bst, CSharpTreeWays.For(TreeProgram.Bst));

    private static readonly Harness<TreeInput, TreeSearch, TreeWay> Rbt = new(TreeProgram.Rbt, CSharpTreeWays.For(TreeProgram.Rbt));

    private static readonly Harness<LambdaTerm, StlcSearch, TermWay> Lambda = new(Stlc.Program, CSharpTermWays.Ways);

    private static readonly Harness<FsubTerm, FsubSearch, TermWay> SystemF = new(Fsub.Program, CSharpFsubWays.Ways);

    /// <summary>One printed answer can't fail: it deletes a key the tree doesn't have, which changes nothing, then says two inserts of one entry into one tree differ. No bug in <c>insert</c> alone does that.</summary>
    private const string CantFail = "InsertDelete no_balance_insert_2: ((T (B) (E) 0 0 (E)),1,1,0) passes";

    /// <summary>
    /// How large the inputs are that the everyday run looks through for a failure smaller than
    /// ours, and the most a person's asking to measure does: past it a search takes minutes.
    /// </summary>
    private static int MostTrees => Measuring.Seeds is null ? 11 : 18;

    /// <summary>
    /// How large the terms are that are looked through for a failure smaller than the paper's, or
    /// one tied with it that we don't list, every day and measuring: there are 8 million of size
    /// 10, the largest answers', which took a search outside this suite.
    /// </summary>
    private static int MostTerms => Measuring.Seeds is null ? 6 : 9;

    [Fact]
    public void The_search_trees_bugs_are_the_paper_s()
    {
        var known = new TreeSearch();
        var tasks = TreeProgram.Bst.Tasks();
        Assert.Equal(53, tasks.Count);
        Assert.Empty(tasks.Select(task => Bst.Differs(task, known)).OfType<string>());
    }

    [Fact]
    public void The_red_black_trees_bugs_are_the_paper_s()
    {
        var known = new TreeSearch();
        var tasks = TreeProgram.Rbt.Tasks();
        Assert.Equal(58, tasks.Count);
        Assert.Equal(34, tasks.Count(task => task.Printed is not null));
        Assert.Equal([CantFail], tasks.Select(task => Rbt.Differs(task, known)).OfType<string>());
    }

    [Fact]
    public void The_answers_we_found_fail_and_nothing_smaller_does()
    {
        var known = TreeSearch.OfZeroes();
        var unknown = new List<string>();
        foreach (var task in TreeProgram.Rbt.Tasks().Where(task => task.Printed is null))
        {
            var ours = TreeProgram.Rbt.Ours(task);
            Assert.All(ours, input => Assert.True(Rbt.Fails(task, input), $"{task}: {input}"));
            var least = ours.Count == 0 ? int.MaxValue : TreeProgram.Rbt.Size(ours[0]);
            Assert.All(ours, input => Assert.Equal(least, TreeProgram.Rbt.Size(input)));
            var found = TreeProgram.Rbt.Smallest(task, MostTrees, known) ?? [];
            Assert.Equal(least > MostTrees, found.Count == 0);
            Assert.DoesNotContain(found, input => !ours.Contains(input));
            if (ours.Count == 0)
            {
                unknown.Add($"{task.Property} {task.Bug}");
            }
        }
        // Its smallest failure is past size 38: this bug shows only where the join is under others.
        Assert.Equal(["DeleteValid miscolor_join_1"], unknown);
    }

    [Fact]
    public void The_programs_with_no_bug_never_fail()
    {
        Assert.True(Bst.IsSound(5));
        Assert.True(Rbt.IsSound(5));
        Assert.True(Lambda.IsSound(8));
        Assert.True(SystemF.IsSound(6));
    }

    [Fact]
    public void The_lambda_calculus_s_bugs_are_the_paper_s()
    {
        var known = new StlcSearch();
        var tasks = Stlc.Program.Tasks();
        Assert.Equal(20, tasks.Count);
        Assert.Empty(tasks.Select(task => Lambda.Differs(task, known)).OfType<string>());
    }

    [Fact]
    public void A_well_typed_draw_always_has_a_type()
    {
        var domain = CSharpTermWays.Ways.Terms(TermWay.Valid);
        for (ulong seed = 0; seed < 1_000; seed++)
        {
            var term = Source.Random(seed).Draw(domain);
            Assert.True(term.TypeIn([]) is not null, term.ToString());
        }
    }

    /// <summary>So a miss is the shrinker's or the order of the choices, not a failure that can't be drawn.</summary>
    [Fact]
    public void The_lambda_calculus_s_answers_can_be_drawn_both_ways()
    {
        foreach (var task in Stlc.Program.Tasks())
        {
            foreach (var way in new[] { TermWay.Any, TermWay.Valid })
            {
                Assert.True(Replays.ChoicesOf(CSharpTermWays.Ways, way, task, task.Printed!) is not null, $"{way} {task}");
            }
        }
    }

    [Fact]
    public void System_f_s_bugs_are_the_paper_s()
    {
        var known = new FsubSearch();
        var tasks = Fsub.Program.Tasks();
        Assert.Equal(36, tasks.Count);
        foreach (var task in tasks)
        {
            var tied = Fsub.Program.Ours(task);
            Assert.Equal(task.Printed, tied.Count == 0 ? null : tied[0]);
            Assert.All(tied, term => Assert.True(SystemF.Fails(task, term), $"{task}: {term}"));
            var least = Fsub.Program.Size(tied[0]);
            Assert.All(tied, term => Assert.Equal(least, Fsub.Program.Size(term)));
            var found = Fsub.Program.Smallest(task, MostTerms, known) ?? [];
            Assert.Equal(least > MostTerms, found.Count == 0);
            Assert.All(found, term => Assert.Contains(term, tied));
            Assert.True(found.Count == 0 || found.Count == tied.Count, task.ToString());
        }
    }

    [Fact]
    public void A_well_typed_draw_of_system_f_always_has_a_type()
    {
        var domain = CSharpFsubWays.Ways.Terms(TermWay.Valid);
        for (ulong seed = 0; seed < 1_000; seed++)
        {
            var term = Source.Random(seed).Draw(domain);
            Assert.True(Around.Nothing("").TypeOf(term) is not null, term.ToString());
        }
    }

    /// <summary>Two bugs' answers are six levels deep, where a type that holds itself is drawn five.</summary>
    [Fact]
    public void All_but_two_of_system_f_s_answers_can_be_drawn_both_ways()
    {
        List<string> CantBeDrawn(TermWay way) =>
            [.. Fsub.Program.Tasks().Where(task => Replays.ChoicesOf(CSharpFsubWays.Ways, way, task, task.Printed!) is null).Select(task => task.Bug)];
        string[] deep = ["tsubst_all_no_tshift", "subst_typ_tabs_no_shift"];
        Assert.Equal([.. deep, .. deep], CantBeDrawn(TermWay.Any));
        Assert.Empty(CantBeDrawn(TermWay.Valid));
    }

    [Fact]
    public void A_function_applied_to_its_argument_gives_the_type_asked_for()
    {
        var types = new FsubSearch();
        var around = Around.Nothing("").WithBound(Evaluating.SystemF.Type.Top);
        var arguments = types.Types(1, 1);
        foreach (var asked in Enumerable.Range(0, 4).SelectMany(size => types.Types(1, size)))
        {
            foreach (var argument in arguments)
            {
                foreach (var function in FsubWays.Functions(around, argument, asked))
                {
                    var body = Assert.IsType<All>(function).Body;
                    Assert.Equal(asked, Evaluating.SystemF.Reduction.TSubst("", 0, argument, body));
                }
            }
        }
    }

    [Fact]
    public void Distances_count_the_labels_that_change()
    {
        static int Apart(string one, string other) => Distance.Between(TreeInput.Read(one), TreeInput.Read(other));
        Assert.Equal(0, Apart("((T (E) 0 0 (E)),1)", "((T (E) 0 0 (E)),1)"));
        Assert.Equal(1, Apart("((T (E) 0 0 (E)),1)", "((T (E) 0 0 (E)),2)"));
        // The empty tree's label becomes the node's, and four more are added.
        Assert.Equal(4, Apart("((E),1)", "((T (E) 0 0 (E)),1)"));
        // A node taken out from between two others leaves the one below in its place.
        const string Chain = "((T (E) 0 0 (T (E) 1 0 (T (E) 2 0 (E)))),0)";
        Assert.Equal(4, Apart(Chain, "((T (E) 0 0 (T (E) 2 0 (E))),0)"));
        // Mirror images are apart, though they're one size: one node goes and another comes.
        Assert.Equal(2, Apart("((T (T (E) 0 0 (E)) 1 0 (E)),0)", "((T (E) 0 0 (T (E) 1 0 (E))),0)"));
        Assert.Equal(1, Apart("((T (B) (E) 0 0 (E)),0)", "((T (R) (E) 0 0 (E)),0)"));
    }

    [Fact]
    public void The_least_change_that_fails_is_named()
    {
        static string? Kind(ulong[] values, System.Func<ulong[], bool> fails) =>
            Moves.Closer(values, candidate => Replays.Shortlex(Replays.ReadAs(candidate), Replays.ReadAs(values)) < 0 && fails(candidate))?.Kind;
        Assert.Equal("one changed", Kind([5, 0], values => values[0] < 5));
        Assert.Equal("two changed", Kind([2, 0], values => values.SequenceEqual([0UL, 1UL])));
        Assert.Equal("equals changed together", Kind([1, 7, 7, 7], values => values.SequenceEqual([1UL, 0UL, 0UL, 0UL])));
        Assert.Equal("a run deleted, one changed", Kind([1, 2, 3], values => values.SequenceEqual([1UL, 4UL])));
        Assert.Null(Kind([0], _ => false));
    }

    /// <summary>The answers' text reads back as itself, as the paper prints it.</summary>
    [Fact]
    public void The_answers_read_as_the_paper_prints_them()
    {
        Assert.All(TreeProgram.Bst.Tasks().Concat(TreeProgram.Rbt.Tasks()).Where(task => task.Printed is not null), task =>
            Assert.Equal(task.Printed, TreeInput.Read(task.Printed!.ToString())));
        Assert.All(Stlc.Program.Tasks(), task => Assert.Equal(task.Printed, LambdaTerm.Read(task.Printed!.ToString())));
        Assert.All(Fsub.Program.Tasks(), task => Assert.Equal(task.Printed, FsubTerm.Read(task.Printed!.ToString())));
    }
}
