using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Files;
using Proptastic.Running;
using Xunit;

namespace Proptastic.Tests.Report;

/// <summary>
/// A test is named by the class it runs in, as its framework says, not the class its method is
/// written in: two classes running one inherited test, or one generic class's, keep apart what
/// they save.
/// </summary>
public class TestClassTests
{
    [Fact]
    public void Two_closed_forms_of_one_generic_class_have_their_own_ids_and_folders()
    {
        var ints = new Identity(typeof(Box<int>), "Keeps");
        var strings = new Identity(typeof(Box<string>), "Keeps");
        Assert.Equal("Proptastic.Tests.Report.Box`1[Int32]#Keeps", ints.Id);
        Assert.Equal("Proptastic.Tests.Report.Box`1[String]#Keeps", strings.Id);
        Assert.NotEqual(Corpus.Folder("kept", ints.Id), Corpus.Folder("kept", strings.Id));
    }

    [Fact]
    public void The_manifest_and_events_name_a_generic_class_as_its_id_does()
    {
        var ints = new Identity(typeof(Box<int>), "Keeps");
        Assert.Equal("Proptastic.Tests.Report.Box`1[Int32]", ints.ClassName);
        Assert.Equal("Box`1[Int32]#Keeps", ints.Named);
    }

    [Fact]
    public void A_generic_class_is_filtered_as_nunit_names_it()
    {
        Assert.Equal(
            "Proptastic.Tests.Report.Pair<Int32,List<String>>.Keeps",
            new Identity(typeof(Pair<int, List<string>>), "Keeps").FullName);
    }

    [Fact]
    public void The_class_the_framework_runs_is_chosen_where_it_is_made_from_the_written_one()
    {
        Assert.Equal(typeof(Box<int>), TestClasses.Chosen(typeof(Box<int>), typeof(Box<>)));
        Assert.Equal(typeof(IntBoxTests), TestClasses.Chosen(typeof(IntBoxTests), typeof(Box<>)));
        Assert.Equal(typeof(FirstInheritingTests), TestClasses.Chosen(typeof(FirstInheritingTests), typeof(InheritedTests)));
        Assert.Equal(typeof(Rerun), TestClasses.Chosen(typeof(TestClassTests), typeof(Rerun)));
        Assert.Equal(typeof(Rerun), TestClasses.Chosen(null, typeof(Rerun)));
    }

    public static TheoryData<Type> Classes() =>
    [
        typeof(Box<int>),
        typeof(Pair<int, string>),
        typeof(Pair<(int, string), int[,]>),
        typeof(Box<List<Dictionary<string, int[][]>>>),
        typeof(Box<int>.Inner),
        typeof(TestClassTests),
    ];

    [Theory]
    [MemberData(nameof(Classes))]
    public void No_id_has_a_space_a_comma_or_a_parenthesis(Type type)
    {
        Assert.DoesNotMatch("[ ,()]", new Identity(type, "Keeps").Id);
        Assert.Equal("Proptastic.Tests.Report.TestClassTests#a_b_c_", new Identity(typeof(TestClassTests), "a b(c)").Id);
    }

    [Fact]
    public void Nested_arguments_and_arrays_are_spelled_without_commas()
    {
        Assert.Equal(
            "Proptastic.Tests.Report.Pair`2[ValueTuple`2[Int32;String];Int32[;]]#Keeps",
            new Identity(typeof(Pair<(int, string), int[,]>), "Keeps").Id);
    }

    [Fact]
    public void A_class_named_by_its_framework_is_found_among_those_loaded()
    {
        Assert.Equal(typeof(FirstInheritingTests), TestClasses.Named(typeof(FirstInheritingTests).FullName));
        Assert.Null(TestClasses.Named("Nowhere.NoSuchTests"));
        Assert.Null(TestClasses.Named(null));
        Assert.Null(TestClasses.Named(""));
    }
}

/// <summary>A generic class a test may be written in.</summary>
public abstract class Box<T>
{
    [Fact]
    public void Its_closed_form_names_the_test()
    {
        var id = Identity.Of(nameof(Its_closed_form_names_the_test))?.Id;
        Assert.Equal($"{GetType().FullName}#{nameof(Its_closed_form_names_the_test)}", id);
        Assert.Contains(GetType().Name, Corpus.Folder("kept", id!), StringComparison.Ordinal);
    }

    /// <summary>A class nested in a generic one, generic with it.</summary>
    public sealed class Inner;
}

/// <summary>A generic class of two type arguments.</summary>
public sealed class Pair<TFirst, TSecond>;

public class IntBoxTests : Box<int>;

public class StringBoxTests : Box<string>;

/// <summary>A test two classes inherit.</summary>
public abstract class InheritedTests
{
    [Fact]
    public void Its_runtime_class_names_the_test()
    {
        var id = Identity.Of(nameof(Its_runtime_class_names_the_test))?.Id;
        Assert.Equal($"{GetType().FullName}#{nameof(Its_runtime_class_names_the_test)}", id);
        Assert.Contains(GetType().Name, Path.GetFileName(Corpus.Folder("kept", id!)), StringComparison.Ordinal);
    }
}

public class FirstInheritingTests : InheritedTests;

public class SecondInheritingTests : InheritedTests;
