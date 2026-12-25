using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Proptastic.Stateful;

namespace Proptastic.Running;

/// <summary>
/// How a try failed, so a shrink keeps to the same failure: the exception's type and the place in
/// the test's own code it came through, else the shape of its message.
/// </summary>
internal sealed partial record Fault(Type Type, string? Place, string Shape)
{
    /// <summary>The fault <paramref name="thrown"/> is, its place the deepest frame in <paramref name="tests"/>.</summary>
    internal static Fault Of(Exception thrown, Assembly tests)
    {
        if (thrown is Traced traced)
        {
            return traced.Keyed(tests);
        }
        if (thrown is Modelling.Unfollowed { Key: { } key })
        {
            // every answer the model doesn't give fails from the same place, its message printing both answers
            return new Fault(thrown.GetType(), key, key);
        }
        var frame = new StackTrace(thrown).GetFrames()
            .FirstOrDefault(frame => frame.GetMethod()?.DeclaringType?.Assembly == tests);
        var place = frame?.GetMethod() is { } method ? $"{method.DeclaringType}.{method.Name}@{frame.GetILOffset()}" : null;
        return new Fault(thrown.GetType(), place, ShapeOf(thrown.Message));
    }

    /// <summary>Whether <paramref name="other"/> is this fault again: the same type from the same place.</summary>
    internal bool Same(Fault other) =>
        Type == other.Type && (Place is not null || other.Place is not null ? Place == other.Place : Shape == other.Shape);

    /// <summary>
    /// <paramref name="message"/> without the values in it: each string in double quotes as
    /// <c>"…"</c>, then each number as <c>#</c>, so <c>3</c> and <c>7</c> are one shape.
    /// </summary>
    internal static string ShapeOf(string message) =>
        Numbers().Replace(Quoted().Replace(message, "\"…\""), "#");

    [GeneratedRegex("\"(?<text>(?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex Quoted();

    [GeneratedRegex("(?<number>-?[0-9]+(?:\\.[0-9]+)?)")]
    private static partial Regex Numbers();
}
