using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Proptastic.Specs;
using Xunit;

namespace Proptastic.Tests.Specs;

/// <summary>The module proptastic writes so a test can follow a spec: each action recording itself in <c>last</c>.</summary>
public class FollowedTests
{
    /// <summary>A config naming its constants, <c>INIT</c> and <c>NEXT</c>.</summary>
    private const string Config = "CONSTANTS\n    Orders = {A, B}\nINIT Init\nNEXT Next\n";

    /// <summary>A desk's spec, its Next a bulleted list inside another, as people write them.</summary>
    private const string Desk = """
        ---- MODULE Desk ----
        \* The desk, as designed: no history variable.
        VARIABLES position, status
        Init == position = 80 /\ status = [o \in Orders |-> "new"]
        Reserve(o) == status[o] = "new" /\ status' = [status EXCEPT ![o] = "approved"]
                      /\ UNCHANGED position
        Execute(o) == status[o] = "approved" /\ position' = position + 15
                      /\ status' = [status EXCEPT ![o] = "done"]
        Audit == UNCHANGED <<position, status>>
        Next == \/ \E o \in Orders : \/ Reserve(o)
                                     \/ Execute(o)  (* a comment \/ Ignored(o) *)
                \/ Audit
        ====
        """;

    private static readonly string Fixtures = Path.GetFullPath(Path.Combine(Here(), "..", "..", "Fixtures", "models", "tla"));

    private static string Here([CallerFilePath] string file = "") => file;

    private static FollowedModule Followed(string spec, string config = Config) => FollowedModule.Of(spec, config);

    private static string Refused(string spec, string config = Config)
    {
        try
        {
            FollowedModule.Of(spec, config);
            return "followed";
        }
        catch (NotFollowable refused)
        {
            return refused.Message;
        }
    }

    private static string Spec(string next) => $"---- MODULE S ----\nVARIABLE x\nNext == {next}\n====\n";

    private static string Shape(string next) => Refused($"---- MODULE S ----\nNext == {next}\n====\n");

    [Fact]
    public void Each_action_records_itself_and_its_arguments()
    {
        var written = Followed(Desk);
        Assert.Equal("DeskFollowed", written.Name);
        Assert.Equal(
            "---- MODULE DeskFollowed ----\n\\* Written by proptastic: spec Desk, as checked for a stateful test.\nEXTENDS Desk\n\nVARIABLE last\n\n"
            + "FollowedInit == Init /\\ last = <<\"Init\">>\n\nFollowedNext == ((\\E o \\in Orders : ((Reserve(o) /\\ last' = <<\"Reserve\", o>>) \\/ "
            + "(Execute(o) /\\ last' = <<\"Execute\", o>>))) \\/ (Audit /\\ last' = <<\"Audit\">>))\n====\n",
            written.Module);
        Assert.Equal("CONSTANTS\n    Orders = {A, B}\nINIT FollowedInit\nNEXT FollowedNext\n", written.Config);
        Assert.Equal(["Reserve", "Execute", "Audit"], written.Actions);
    }

    [Fact]
    public void The_modules_for_the_specs_the_tests_follow_are_the_other_editions()
    {
        string Read(string name) => File.ReadAllText(Path.Combine(Fixtures, name));
        var reserve = Followed(Read("Reserve.tla"), Read("Reserve.cfg"));
        Assert.Equal(
            "---- MODULE ReserveFollowed ----\n\\* Written by proptastic: spec Reserve, as checked for a stateful test.\nEXTENDS Reserve\n\nVARIABLE last\n\n"
            + "FollowedInit == Init /\\ last = <<\"Init\">>\n\nFollowedNext == (\\E o \\in Orders : ((Reserve(o) /\\ last' = <<\"Reserve\", o>>) \\/ "
            + "(Execute(o) /\\ last' = <<\"Execute\", o>>) \\/ (Crash(o) /\\ last' = <<\"Crash\", o>>) \\/ (Expire(o) /\\ last' = <<\"Expire\", o>>)))\n====\n",
            reserve.Module);
        Assert.EndsWith("INIT FollowedInit\nNEXT FollowedNext\nINVARIANT Within\nINVARIANT Accounted\n", reserve.Config, StringComparison.Ordinal);
        var counter = Followed(Read("Counter.tla"), Read("Counter.cfg"));
        Assert.Contains("FollowedNext == ((Increment /\\ last' = <<\"Increment\">>) \\/ (Reset /\\ last' = <<\"Reset\">>))\n", counter.Module, StringComparison.Ordinal);
        Assert.Equal("CONSTANT Max = 8\nINIT FollowedInit\nNEXT FollowedNext\n", counter.Config);
    }

    [Fact]
    public void The_graphs_module_stops_TLC_past_ten_thousand_states()
    {
        var graph = Followed(Desk).Graph;
        Assert.Equal("DeskGraph", graph.Name);
        Assert.Equal(
            "---- MODULE DeskGraph ----\n\\* Written by proptastic: spec Desk's graph, dumped only up to 10,000 states.\nEXTENDS DeskFollowed\n\n"
            + "FollowedTLC == INSTANCE TLC\n\nFollowedStates == FollowedTLC!TLCGet(\"distinct\") <= 10000\n====\n",
            graph.Module);
        Assert.Equal("CONSTANTS\n    Orders = {A, B}\nINIT FollowedInit\nNEXT FollowedNext\nINVARIANT FollowedStates\n", graph.Config);
        Assert.Equal(["Reserve", "Execute", "Audit"], graph.Actions);
    }

    [Fact]
    public void A_spec_that_keeps_last_is_checked_as_it_is()
    {
        var written = Followed(Desk.Replace("VARIABLES position, status", "VARIABLES position, last, status", StringComparison.Ordinal));
        Assert.Equal(Config, written.Config);
        Assert.Empty(written.Actions);
        Assert.Equal("---- MODULE DeskFollowed ----\n\\* Written by proptastic: spec Desk, as checked for a stateful test.\nEXTENDS Desk\n\n====\n", written.Module);
        Assert.Empty(Followed(Desk.Replace("VARIABLES position, status", "VARIABLE last", StringComparison.Ordinal)).Actions);
        Assert.Equal(
            "the spec uses `last` at line 4, a name proptastic adds",
            Refused(Desk.Replace("VARIABLES position, status", "VARIABLES position, status\nlast == 1", StringComparison.Ordinal)));
        Assert.Equal("the spec uses `last` at line 3, a name proptastic adds", Refused(Desk.Replace("VARIABLES position, status", "VARIABLES position status last", StringComparison.Ordinal)));
        Assert.Equal("followed", Refused(Desk.Replace("VARIABLES position, status", "VARIABLES position,", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_bullet_ends_at_its_column_not_at_the_end()
    {
        var written = Followed("---- MODULE Two ----\nVARIABLE x\nInit == x = 0\nNext ==\n  \\/ \\E n \\in {1, 2} :\n       \\/ Up(n)\n       \\/ Down(n)\n  \\/ Reset\n====\n");
        Assert.Contains(
            "FollowedNext == ((\\E n \\in {1, 2} : ((Up(n) /\\ last' = <<\"Up\", n>>) \\/ (Down(n) /\\ last' = <<\"Down\", n>>))) \\/ (Reset /\\ last' = <<\"Reset\">>))",
            written.Module,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Brackets_calls_and_a_lone_action_are_read()
    {
        Assert.Contains(
            "FollowedNext == (((A /\\ last' = <<\"A\">>) \\/ (B(1, f[2]) /\\ last' = <<\"B\", 1, f[2]>>)) \\/ (C /\\ last' = <<\"C\">>))",
            Followed(Spec("(A \\/ B(1, f[2])) \\/ C()")).Module,
            StringComparison.Ordinal);
        var lone = Followed(Spec("Step"));
        Assert.Contains("FollowedNext == (Step /\\ last' = <<\"Step\">>)\n", lone.Module, StringComparison.Ordinal);
        Assert.Equal(["Step"], lone.Actions);
        Assert.Equal(["A"], Followed(Spec("A \\/ A")).Actions);
        Assert.Contains(
            "FollowedNext == (\\E a \\in {<<1, 2>>} : (\\E b \\in (S) : (Go(a, b) /\\ last' = <<\"Go\", a, b>>)))",
            Followed(Spec("\\E a \\in {<<1, 2>>} : \\E b \\in (S) : Go(a, b)")).Module,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_next_of_any_other_shape_is_refused_saying_where()
    {
        Assert.Equal(
            "Next has `UNCHANGED` at line 12, where it can have only actions joined by \\/, each perhaps under \\E",
            Refused(Desk.Replace("\\/ Audit", "\\/ UNCHANGED position", StringComparison.Ordinal)));
        Assert.Equal(
            "Next has `/\\` at line 12, where it can have only actions joined by \\/, each perhaps under \\E",
            Refused(Desk.Replace("\\/ Audit", "\\/ Audit /\\ position > 0", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_next_that_ends_early_or_has_what_isnt_an_action_is_refused()
    {
        Assert.Equal("Next ends where an action was expected", Shape(""));
        Assert.Equal("Next ends where an action was expected", Shape("A \\/"));
        Assert.Equal("Next ends early", Shape("(A"));
        Assert.Equal("Next ends early", Shape("\\E x"));
        Assert.Equal("Next has `:` at line 2, where it can have only actions joined by \\/, each perhaps under \\E", Shape("\\E : A"));
        Assert.Equal("Next ends early", Shape("A(1"));
        Assert.StartsWith("Next has `)`", Shape("(A))"), StringComparison.Ordinal);
        Assert.StartsWith("Next has `B` at line 2", Shape("A B"), StringComparison.Ordinal);
        Assert.Equal("Next ends where an action was expected", Shape("\\E x \\in S :"));
        Assert.StartsWith("Next has `1` at line 2", Shape("1"), StringComparison.Ordinal);
        Assert.StartsWith("Next has `1` at line 2", Shape("(1)"), StringComparison.Ordinal);
        Assert.StartsWith("Next has `B` at line 4", Refused("---- MODULE S ----\nNext ==\n  \\/ A\n    B\n====\n"), StringComparison.Ordinal);
        Assert.StartsWith("Next has `B` at line 4", Refused("---- MODULE S ----\nNext ==\n  \\/ A\n  B\n====\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_item_goes_on_over_lines_indented_past_its_bullet()
    {
        Assert.Contains(
            "FollowedNext == (((A /\\ last' = <<\"A\">>) \\/ (B /\\ last' = <<\"B\">>)) \\/ (C /\\ last' = <<\"C\">>))",
            Followed("---- MODULE S ----\nNext ==\n  \\/ A\n     \\/ B\n  \\/ C\n====\n").Module,
            StringComparison.Ordinal);
        Assert.Contains("(\\E x \\in {y \\in S : y > 1} : (Go(x) /\\ last' = <<\"Go\", x>>))", Followed(Spec("\\E x \\in {y \\in S : y > 1} : Go(x)")).Module, StringComparison.Ordinal);
        Assert.Contains(
            "((A /\\ last' = <<\"A\">>) \\/ ((B /\\ last' = <<\"B\">>) \\/ (C /\\ last' = <<\"C\">>)))",
            Followed("---- MODULE S ----\nNext ==\n  \\/ A\n  \\/ B \\/ C\n====\n").Module,
            StringComparison.Ordinal);
        Assert.Contains("<<\"Right\">>", Followed("---- MODULE S ----\nOther ==\n  Next == Wrong\nNext == Right\n====\n").Module, StringComparison.Ordinal);
    }

    [Fact]
    public void A_config_that_names_a_specification_or_no_next_is_refused()
    {
        Assert.Equal(
            "the config names a SPECIFICATION: name its INIT and NEXT instead, which proptastic can add a history variable to",
            Refused(Desk, "SPECIFICATION Spec\nINVARIANT Ok\n"));
        Assert.Equal("the config names no NEXT", Refused(Desk, "INIT Init\n"));
        Assert.Equal("the config names no INIT", Refused(Desk, "NEXT Next\n"));
        Assert.Equal("the spec has no MODULE line", Refused("VARIABLE x"));
        Assert.Equal("the spec has no definition `Missing ==` at the start of a line", Refused(Desk, "INIT Init\nNEXT Missing\n"));
        var twice = Followed(Desk, "INIT Other\nINIT Init\nNEXT Next \\* NEXT Gone\n");
        Assert.Contains("FollowedInit == Init /\\ ", twice.Module, StringComparison.Ordinal);
        Assert.Equal("INIT FollowedInit\nINIT Init\nNEXT FollowedNext \\* NEXT Gone\n", twice.Config);
    }

    [Fact]
    public void A_declaration_or_a_definition_ends_where_TLA_ends_it()
    {
        Assert.Equal("the spec uses `last` at line 2, a name proptastic adds", Refused("---- MODULE S ----\nVARIABLES a, \"x\", last\n"));
        Assert.Empty(Followed("---- MODULE S ----\nNext == A\nVARIABLES a, last").Actions);
        Assert.Equal(["A"], Followed("---- MODULE S ----\nNext == A\nVARIABLES a,").Actions);
        Assert.Equal(["A"], Followed("---- MODULE S ----\nNext == A\n----\n====\n").Actions);
        Assert.Equal(["A", "B"], Followed("---- MODULE S ----\nNext == A\n\\/ B\n====\n").Actions);
        Assert.Equal("Next ends where an action was expected", Refused(Spec("(A \\/ )")));
        Assert.Contains("FollowedInit == My_Init /\\", Followed(Desk, "INIT My_Init\nNEXT Next\n").Module, StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_proptastic_adds_is_refused()
    {
        Assert.Equal(
            "the spec uses `FollowedNext` at line 9, a name proptastic adds",
            Refused(Desk.Replace("Audit ==", "FollowedNext == TRUE\nAudit ==", StringComparison.Ordinal)));
        Assert.NotEqual("followed", Refused(Desk.Replace("Audit ==", "TracedSteps == TRUE\nAudit ==", StringComparison.Ordinal)));
        Assert.Equal("the spec has no MODULE line", Refused("MODULE\n"));
        Assert.Equal("the spec has no MODULE line", Refused("MODULE 1\n"));
        Assert.NotEqual("followed", Refused(Desk.Replace("Next ==", " Next ==", StringComparison.Ordinal)));
        Assert.NotEqual("followed", Refused(Desk.Replace("Next ==", "Next\n==", StringComparison.Ordinal)));
        Assert.Equal("the spec has no definition `Next ==` at the start of a line", Refused("---- MODULE S ----\nNext"));
    }

    [Fact]
    public void The_configs_init_and_next_are_renamed_once()
    {
        Assert.Equal(
            "INIT  FollowedInit\nNEXT\tFollowedNext\nINIT Again",
            FollowedModule.Replaced(FollowedModule.Replaced("INIT  Init\nNEXT\tNext\nINIT Again", "INIT", "FollowedInit"), "NEXT", "FollowedNext"));
        Assert.Equal("XINIT Init", FollowedModule.Replaced("XINIT Init", "INIT", "F"));
        Assert.Equal("INITs", FollowedModule.Replaced("INITs", "INIT", "F"));
        Assert.Equal("INIT ", FollowedModule.Replaced("INIT ", "INIT", "F"));
        Assert.Equal("_INIT A INIT F", FollowedModule.Replaced("_INIT A INIT B", "INIT", "F"));
        Assert.Equal("INIT F", FollowedModule.Replaced("INIT My_Init", "INIT", "F"));
        Assert.Equal("INIT F.", FollowedModule.Replaced("INIT A.", "INIT", "F"));
    }

    [Fact]
    public void Source_is_tokens_its_comments_blanked()
    {
        Assert.Equal("a     \n     d     \nf", Tokens.Uncommented("a (* b\nc *) d \\* e\nf"));
        Assert.Equal("(* open", Tokens.Uncommented("(* open"));
        Assert.Equal("           x", Tokens.Uncommented("(* a * b *)x"));
        Assert.Equal("      ", Tokens.Uncommented("\\* end"));
        Assert.Equal("(*) x", Tokens.Uncommented("(*) x"));
        Assert.Equal(
            ["A", "==", "\\E", "x", "\\in", "{", "1", "}", ":", "<<", "\"s\\\"\"", ">>", "/\\", "x", "'", ">", "=", "12", "é"],
            Tokens.Of("A == \\E x \\in {1} : <<\"s\\\"\">> /\\ x' >= 12\n  é").Select(token => token.Text));
    }
}
