using System;
using System.Collections.Generic;
using Proptastic.Modelling;
using Proptastic.Specs;
using Xunit;

namespace Proptastic.Tests.Specs;

/// <summary>An order's status, a sum type: each case a record of an abstract record.</summary>
public abstract record SpecStatus
{
    public sealed record Fresh : SpecStatus;

    public sealed record Moved(int From, int To) : SpecStatus;
}

/// <summary>An order of the test's own, saying its TLA+ value itself.</summary>
public sealed record SpecOrder(int Id) : ITlaValue
{
    public string Tla => $"[id |-> {Id}, held |-> {{}}, open |-> TRUE, kept |-> {{<<\"s\">>}}]";
}

/// <summary>A value of the test's own whose TLA+ isn't a value.</summary>
public sealed record Unreadable : ITlaValue
{
    public string Tla => "<<";
}

/// <summary>Orders, an enum.</summary>
public enum SpecName
{
    Alpha,
    Beta,
}

/// <summary>TLA+ values: TLC's, read; the code's, written as a model's JSON writes them; and how one is allowed as the other.</summary>
public class TlaTests
{
    /// <summary>TLC's text <paramref name="text"/>, read; <c>Other</c> with why when it isn't a value.</summary>
    private static Tla Read(string text)
    {
        try
        {
            return TlaReader.Read(text);
        }
        catch (NotTla unread)
        {
            return new Tla.Other(unread.Message);
        }
    }

    /// <summary><paramref name="value"/> as the code gives it, inside a variable's state.</summary>
    private static Tla Code(object? value) => TlaJson.State(new Dictionary<string, object?> { ["v"] = value })["v"];

    private static int[] Ints(params int[] items) => items;

    private static double[] Doubles(params double[] items) => items;

    private static Tla.Map Map(params (string Key, Tla Value)[] entries) => new(entries);

    private static readonly Tla One = new Tla.Number("1");

    private static readonly Tla Two = new Tla.Number("2");

    [Fact]
    public void TLCs_values_are_read_as_data()
    {
        Assert.Equal(new Tla.Number("-3"), Read("-3"));
        Assert.Equal(new Tla.Bool(true), Read(" TRUE "));
        Assert.Equal(new Tla.Bool(false), Read("FALSE"));
        Assert.Equal(new Tla.Text("A"), Read("A"));
        Assert.Equal(new Tla.Text("a-b_1"), Read("a-b_1"));
        Assert.Equal(new Tla.Text("say \"hi\""), Read("\"say \\\"hi\\\"\""));
        Assert.Equal(new Tla.Seq([new Tla.Text("Reserve"), new Tla.Text("A")]), Read("<<\"Reserve\", A>>"));
        Assert.Equal(new Tla.Seq([]), Read("<< >>"));
        Assert.Equal(new Tla.SetOf([]), Read("{}"));
        Assert.Equal(new Tla.SetOf([One, Two]), Read("{1, 2}"));
        Assert.Equal(new Tla.Number("3"), Read("(3)"));
        Assert.Equal(new Tla.Text("é→"), Read("\"é→\""));
    }

    [Fact]
    public void A_function_and_a_record_are_their_keys_text_sorted()
    {
        Assert.Equal(Map(("2", new Tla.Bool(true)), ("A", new Tla.Text("done")), ("B", new Tla.Text("new"))), Read("(B :> \"new\" @@ A :> \"done\" @@ 2 :> TRUE)"));
        Assert.Equal(Map(("a", new Tla.Seq([])), ("b", One)), Read("[b |-> 1, a |-> <<>>]"));
        Assert.Equal(Map(), Read("[ ]"));
        Assert.Equal(Map(("[1, 2]", new Tla.Number("3"))), Read("(<<1, 2>> :> 3)"));
        Assert.Equal(Map(("a", Two)), Tla.Sorted([("a", One), ("a", Two)]));
    }

    [Theory]
    [InlineData("<<1 2>>", "expected '>>' at 4 of <<1 2>>")]
    [InlineData("1 2", "expected the end at 2 of 1 2")]
    [InlineData("", "expected a value at 0 of ")]
    [InlineData("\"open", "expected '\"' at 5 of \"open")]
    [InlineData("[a = 1]", "expected '|->' at 3 of [a = 1]")]
    [InlineData("(a :> 1 b)", "expected ')' at 8 of (a :> 1 b)")]
    [InlineData("[a |-> 1 b]", "expected ']' at 9 of [a |-> 1 b]")]
    [InlineData("{1", "expected '}' at 2 of {1")]
    [InlineData("\"a\\", "expected '\"' at 3 of \"a\\")]
    [InlineData("é 1", "expected the end at 3 of é 1")]
    [InlineData("(", "expected a value at 1 of (")]
    [InlineData("(a b", "expected ')' at 3 of (a b")]
    [InlineData("(a :> )", "expected a value at 6 of (a :> )")]
    [InlineData("[ |-> 1]", "expected a value at 2 of [ |-> 1]")]
    [InlineData("[a |-> ]", "expected a value at 7 of [a |-> ]")]
    public void What_isnt_a_value_says_where(string text, string why) => Assert.Equal(new Tla.Other("not a TLA+ value: " + why), Read(text));

    [Fact]
    public void The_codes_values_are_written_as_a_models_JSON_writes_them_untagged()
    {
        Assert.Equal(new Tla.Number("7"), Code(7UL));
        Assert.Equal(new Tla.Text("approved"), Code("approved"));
        Assert.Equal(new Tla.Bool(true), Code(true));
        Assert.Equal(new Tla.Text("Alpha"), Code(SpecName.Alpha));
        Assert.Equal(new Tla.Text("Fresh"), Code(new SpecStatus.Fresh()));
        Assert.Equal(Map(("from", One), ("to", Two)), Code(new SpecStatus.Moved(1, 2)));
        Assert.Equal(new Tla.Seq([One]), Code(new List<byte> { 1 }));
        Assert.Equal(new Tla.SetOf([One]), Code(new HashSet<byte> { 1 }));
        Assert.Equal(Map(("a", Two), ("b", One)), Code(new Dictionary<string, int> { ["b"] = 1, ["a"] = 2 }));
        Assert.Equal(new Tla.Other("null"), Code(null));
        Assert.Equal(new Tla.Other("1.5"), Code(1.5));
        var order = Map(("held", new Tla.SetOf([])), ("id", new Tla.Number("4")), ("kept", new Tla.SetOf([new Tla.Seq([new Tla.Text("s")])])), ("open", new Tla.Bool(true)));
        Assert.Equal(order, Code(new SpecOrder(4)));
        Assert.Equal(new Tla.Seq([order]), Code(new[] { new SpecOrder(4) }));
    }

    [Fact]
    public void A_state_is_an_object_or_a_map()
    {
        Assert.Equal(
            new Dictionary<string, Tla> { ["i"] = One, ["status"] = new Tla.Text("Fresh") },
            TlaJson.State(new { i = 1, status = (SpecStatus)new SpecStatus.Fresh() }));
        Assert.Equal(
            "Spec(…)'s variables are an object or a map of each variable's value, and they gave [1]",
            Assert.Throws<NotTla>(() => TlaJson.State(Ints(1))).Message);
        Assert.Equal("not a TLA+ value: expected a value at 2 of <<", Assert.Throws<NotTla>(() => Code(new Unreadable())).Message);
        Assert.StartsWith("Spec(…)'s variables couldn't be written: ", Assert.Throws<NotTla>(() => Code(new Dictionary<object, int> { [1.5] = 1 })).Message, StringComparison.Ordinal);

        // Outside a spec, an ITlaValue is as a model's JSON writes it, and a sum type's case tagged.
        Assert.Equal("""{"id":4}""", Written.Of(new SpecOrder(4)).Line);
        Assert.Equal("""{"Moved":{"from":1,"to":2}}""", Written.Of(new SpecStatus.Moved(1, 2)).Line);
    }

    [Fact]
    public void A_value_is_shown_plainly()
    {
        Assert.Equal("{s=[1, 2], t=[a, true], u={A=B}}", Read("[s |-> {1, 2}, t |-> <<a, TRUE>>, u |-> (A :> B)]").Plainly);
        Assert.Equal("null", new Tla.Other("null").Plainly);
        Assert.Equal("position = 80, status = {A=1}", Tla.Variables(new Dictionary<string, Tla> { ["status"] = Read("(A :> 1)"), ["position"] = new Tla.Number("80") }));
    }

    [Fact]
    public void A_specs_set_is_a_collection_of_its_members_each_once_in_any_order()
    {
        var set = Read("{1, 2}");
        Assert.True(Tla.Allows(set, Code(Ints(2, 1))));
        Assert.True(Tla.Allows(set, Code(new HashSet<int> { 1, 2 })));
        Assert.False(Tla.Allows(set, Code(Ints(1, 1))));
        Assert.False(Tla.Allows(set, Code(Ints(1, 1, 2))));
        Assert.False(Tla.Allows(set, Code(Ints(1, 3))));
        Assert.False(Tla.Allows(set, Code(Ints(3, 1))));
        Assert.False(Tla.Allows(set, Code(Ints(1))));
        Assert.False(Tla.Allows(set, Code(1)));
        Assert.False(Tla.Allows(Read("{1, 1}"), Code(Ints(1, 2))));
    }

    [Fact]
    public void A_sequence_is_a_list_in_order_and_a_function_an_object()
    {
        var sequence = Read("<<1, 2>>");
        Assert.True(Tla.Allows(sequence, Code(Ints(1, 2))));
        Assert.False(Tla.Allows(sequence, Code(Ints(2, 1))));
        Assert.False(Tla.Allows(sequence, Code(Ints(1))));
        Assert.False(Tla.Allows(sequence, Code(new HashSet<int> { 1, 2 })));
        var function = Read("(A :> 1 @@ B :> 2)");
        Assert.True(Tla.Allows(function, Code(new Dictionary<string, int> { ["A"] = 1, ["B"] = 2 })));
        Assert.False(Tla.Allows(function, Code(new Dictionary<string, int> { ["A"] = 1, ["C"] = 2 })));
        Assert.False(Tla.Allows(function, Code(new Dictionary<string, int> { ["A"] = 1 })));
        Assert.False(Tla.Allows(function, Code(new Dictionary<string, int> { ["A"] = 1, ["B"] = 3 })));
        Assert.True(Tla.Allows(Read("<<>>"), Code(new Dictionary<string, int>())));
        Assert.True(Tla.Allows(Map(), Code(Array.Empty<int>())));
        Assert.False(Tla.Allows(Read("<<>>"), Code(new Dictionary<string, int> { ["A"] = 1 })));
        Assert.False(Tla.Allows(function, Code(Array.Empty<int>())));
    }

    [Fact]
    public void A_number_a_string_and_a_boolean_are_themselves()
    {
        Assert.True(Tla.Allows(new Tla.Number("3"), Code(3)));
        Assert.False(Tla.Allows(new Tla.Number("3"), Code(4)));
        Assert.True(Tla.Allows(new Tla.Text("A"), Code("A")));
        Assert.False(Tla.Allows(new Tla.Text("A"), Code("B")));
        Assert.True(Tla.Allows(new Tla.Bool(true), Code(true)));
        Assert.False(Tla.Allows(new Tla.Bool(true), Code("TRUE")));
        Assert.False(Tla.Allows(new Tla.Other("null"), new Tla.Other("null")));
    }

    [Fact]
    public void A_state_is_the_specs_in_the_variables_the_code_names()
    {
        var spec = new Dictionary<string, Tla> { ["i"] = One, ["last"] = new Tla.Seq([]) };
        Assert.True(Tla.IsState(spec, new Dictionary<string, Tla> { ["i"] = One }));
        Assert.False(Tla.IsState(spec, new Dictionary<string, Tla> { ["i"] = Two }));
        Assert.False(Tla.IsState(spec, new Dictionary<string, Tla> { ["j"] = One }));
        Assert.True(Tla.IsState(spec, new Dictionary<string, Tla>()));
    }

    [Fact]
    public void What_differs_goes_down_to_the_value_that_does()
    {
        var spec = new Dictionary<string, Tla>
        {
            ["reserved"] = new Tla.Number("15"),
            ["status"] = Read("(A :> \"approved\" @@ B :> \"rejected\")"),
            ["queue"] = Read("<<1, 2>>"),
            ["held"] = Read("{1}"),
        };
        var did = new Dictionary<string, Tla>
        {
            ["reserved"] = new Tla.Number("30"),
            ["status"] = Read("(A :> \"approved\" @@ B :> \"approved\")"),
            ["queue"] = Read("<<1, 3>>"),
            ["held"] = Read("<<1>>"),
            ["new"] = One,
        };
        Assert.Equal(["new null → 1", "queue[2] 2 → 3", "reserved 15 → 30", "status[B] rejected → approved"], TlaWriting.Differences(spec, did));
        Assert.Equal(["status {A=1} → {B=1}"], TlaWriting.Differences(new Dictionary<string, Tla> { ["status"] = Read("(A :> 1)") }, new Dictionary<string, Tla> { ["status"] = Read("(B :> 1)") }));
        Assert.Equal(["queue [1, 2] → [1, 2, 3]"], TlaWriting.Differences(spec, new Dictionary<string, Tla> { ["queue"] = Read("<<1, 2, 3>>") }));
        var more = new Dictionary<string, Tla> { ["f"] = Read("(A :> 1 @@ B :> 2)") };
        var less = new Dictionary<string, Tla> { ["f"] = Read("(A :> 1)") };
        Assert.Equal(["f {A=1, B=2} → {A=1}"], TlaWriting.Differences(more, less));
        Assert.Equal(["f {A=1} → {A=1, B=2}"], TlaWriting.Differences(less, more));
    }

    [Fact]
    public void The_nearest_state_the_spec_allowed_is_the_one_with_fewest_differences()
    {
        var did = new Dictionary<string, Tla> { ["a"] = One, ["b"] = One };
        IReadOnlyDictionary<string, Tla>[] allowed =
        [
            new Dictionary<string, Tla> { ["a"] = Two, ["b"] = Two }, did, new Dictionary<string, Tla> { ["a"] = new Tla.Number("3"), ["b"] = One },
            new Dictionary<string, Tla> { ["a"] = One, ["b"] = new Tla.Number("4") },
        ];
        Assert.EndsWith("\n  differs a 3 → 1", TlaWriting.Detail(allowed, [], did), StringComparison.Ordinal);
        Assert.Equal("  allowed nothing: the spec has no such step here\n  did     a = 1, b = 1", TlaWriting.Detail([], [], did));
    }

    /// <summary>The models' names a value is written back among: a text that's one is written bare.</summary>
    private static readonly string[] WrittenModels = ["A", "B"];

    /// <summary><paramref name="value"/> written back as TLA+, among <see cref="WrittenModels"/>, or <c>refused</c>.</summary>
    private static string WrittenBack(Tla value)
    {
        try
        {
            return value.Written(WrittenModels);
        }
        catch (NotTla)
        {
            return "refused";
        }
    }

    [Fact]
    public void A_plain_value_is_written_back_as_TLA()
    {
        Assert.Equal("TRUE", WrittenBack(new Tla.Bool(true)));
        Assert.Equal("FALSE", WrittenBack(new Tla.Bool(false)));
        Assert.Equal("-4", WrittenBack(new Tla.Number("-4")));
        Assert.Equal("A", WrittenBack(new Tla.Text("A")));
        Assert.Equal("\"C\"", WrittenBack(new Tla.Text("C")));
        Assert.Equal("\"say \\\"\\\\\"", WrittenBack(new Tla.Text("say \"\\")));
    }

    [Fact]
    public void A_set_a_sequence_and_a_function_are_written_back_as_TLA()
    {
        Assert.Equal("{1, 2}", WrittenBack(Read("{1, 2}")));
        Assert.Equal("<<1, 2>>", WrittenBack(Read("<<1, 2>>")));
        Assert.Equal("[key \\in {} |-> 0]", WrittenBack(Map()));
        Assert.Equal("(2 :> <<>> @@ A :> \"new\" @@ \"c\" :> {})", WrittenBack(Read("(A :> \"new\" @@ 2 :> <<>> @@ c :> {})")));
    }

    [Fact]
    public void A_value_TLA_has_no_form_for_is_refused()
    {
        Assert.Equal("TLA+ has no value null", Assert.Throws<NotTla>(() => Map(("A", new Tla.Other("null"))).Written(WrittenModels)).Message);
        Assert.Equal("refused", WrittenBack(new Tla.Seq([new Tla.Other("1.5")])));
        Assert.Equal("refused", WrittenBack(new Tla.SetOf([new Tla.Other("1.5")])));
    }

    [Fact]
    public void Only_a_whole_number_is_whole()
    {
        Assert.False(Tla.Whole("-"));
        Assert.False(Tla.Whole("1a"));
        Assert.True(Tla.Whole("-12"));
    }

    /// <summary>Whether the spec's value <paramref name="spec"/>, TLC's text, is the step's argument <paramref name="argument"/>.</summary>
    private static bool Matches(string spec, object? argument) => TlaArguments.Plain(argument) is { } plain && TlaArguments.IsArgument(TlaReader.Read(spec), plain);

    [Fact]
    public void A_steps_argument_is_the_specs_only_of_its_own_kind()
    {
        Assert.False(Matches("\"1\"", 1));
        Assert.False(Matches("\"true\"", true));
        Assert.False(Matches("1", 1.0));
        Assert.False(Matches("1", "1"));
        Assert.False(Matches("TRUE", "TRUE"));
        Assert.False(Matches("<<1, 2>>", Ints(2, 1)));
        Assert.False(Matches("{1, 2}", Ints(1, 2)));
        Assert.False(Matches("<<1, 2>>", new HashSet<int> { 1, 2 }));
        Assert.False(Matches("[from |-> 1, to |-> 2]", new SpecStatus.Moved(1, 2)));
        Assert.False(Matches("<<1>>", Doubles(1.0)));
        Assert.Null(TlaArguments.Plain(new SpecStatus.Moved(1, 2)));
        Assert.Null(TlaArguments.Plain(Doubles(1.0)));
        Assert.Null(TlaArguments.Plain(null));
    }

    [Fact]
    public void A_steps_argument_of_the_specs_own_kind_is_it()
    {
        Assert.True(Matches("A", "A"));
        Assert.True(Matches("Alpha", SpecName.Alpha));
        Assert.False(Matches("Alpha", SpecName.Beta));
        Assert.True(Matches("\"A\"", "A"));
        Assert.True(Matches("A", 'A'));
        Assert.True(Matches("1", (byte)1));
        Assert.True(Matches("-2", -2));
        Assert.False(Matches("2", 3UL));
        Assert.True(Matches("TRUE", true));
        Assert.False(Matches("TRUE", false));
        Assert.True(Matches("<<1, 2>>", Ints(1, 2)));
        Assert.False(Matches("<<1, 2>>", Ints(1)));
        Assert.True(Matches("<<>>", Array.Empty<int>()));
        Assert.True(Matches("[id |-> 4, held |-> {}, open |-> TRUE, kept |-> {<<\"s\">>}]", new SpecOrder(4)));
        Assert.True(Matches("(A :> <<1>> @@ B :> <<>>)", new Dictionary<string, int[]> { ["B"] = [], ["A"] = [1] }));
        Assert.True(Matches("<<>>", new Dictionary<string, int>()));
        Assert.False(Matches("<<1>>", new Dictionary<string, int>()));
        Assert.False(Matches("(A :> 1)", new Dictionary<string, int> { ["A"] = 2 }));
        Assert.False(Matches("(A :> 1)", new Dictionary<string, int> { ["A"] = 1, ["B"] = 1 }));
        Assert.True(Matches("{1, 2}", new HashSet<int> { 2, 1 }));
        Assert.False(Matches("{1}", new HashSet<int> { 1, 2 }));
        Assert.True(Matches("{<<1>>}", new HashSet<int[]> { Ints(1) }));
    }
}
