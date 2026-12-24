using Proptastic.Report;
using Xunit;

namespace Proptastic.Tests.Explain;

/// <summary>Where two printed values differ, and a value with parts left out as a pattern leaves them out.</summary>
public class ElisionTests
{
    private static Items List(params string[] items) => new("[", [.. System.Array.ConvertAll(items, item => (Spelled)new Text(item))], "]");

    private static Items Point(string x, string name) =>
        new("Point { ", [new Field("X = ", new Text(x)), new Field("Name = ", new Text(name))], " }");

    [Fact]
    public void The_same_value_differs_nowhere()
    {
        Assert.Null(Elision.Differs(List("0", "1"), List("0", "1")));
        Assert.Null(Elision.Differs(List(), List()));
    }

    [Fact]
    public void One_item_that_differs_is_the_way_to_it()
    {
        Assert.Equal([1], Elision.Differs(List("0", "1"), List("0", "2")));
        Assert.Equal([1, 0], Elision.Differs(Point("3", "\"\""), Point("3", "\"a\"")));
    }

    [Fact]
    public void Two_items_that_differ_or_another_shape_are_the_whole()
    {
        Assert.Equal([], Elision.Differs(List("0", "1"), List("1", "2")));
        Assert.Equal([], Elision.Differs(List("0"), List("0", "1")));
        Assert.Equal([], Elision.Differs(new Text("1"), List("1")));
    }

    [Fact]
    public void An_item_or_a_records_field_can_be_left_out_but_not_the_whole()
    {
        Assert.Equal([1], Elision.Elidable(List("0", "1"), [1]));
        Assert.Equal([1], Elision.Elidable(Point("3", "\"\""), [1, 0]));
        Assert.Null(Elision.Elidable(List("0"), []));
        Assert.Null(Elision.Elidable(List("0"), [3]));
    }

    [Fact]
    public void An_item_left_out_is_an_underscore_and_a_field_keeps_its_name()
    {
        Assert.Equal("[_, _, 9]", Elision.Elided(List("0", "0", "9"), [[0], [1]]).Flat);
        Assert.Equal("Point { X = 3, Name = _ }", Elision.Elided(Point("3", "\"\""), [[1]]).Flat);
        Spelled nested = new Items("(", [List("0", "1"), new Text("6")], ")");
        Assert.Equal("([_, 1], 6)", Elision.Elided(nested, [[0, 0]]).Flat);
        Assert.Equal("[0]", Elision.Elided(List("0"), []).Flat);
    }
}
