using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace CoveredSample;

/// <summary>Each method a shape the compiler rewrites: branches, a switch, an iterator, async, a lambda, handlers.</summary>
public static class Shapes
{
    private static readonly object Gate = new();

    public static int Sign(int number) => number > 0 ? 1 : number < 0 ? -1 : 0;

    public static string Named(int day) => day switch
    {
        0 => "Sunday",
        6 => "Saturday",
        >= 1 and <= 5 => "weekday",
        _ => throw new ArgumentOutOfRangeException(nameof(day)),
    };

    public static string Kind(object value) => value switch
    {
        int whole when whole % 2 == 0 => $"even {whole}",
        int => "odd",
        string { Length: 0 } => "empty",
        string text => $"text of {text.Length}",
        null => "nothing",
        _ => value.GetType().Name,
    };

    public static IEnumerable<int> Evens(int most)
    {
        for (var number = 0; number <= most; number++)
        {
            if (number % 2 == 0)
            {
                yield return number;
            }
        }
    }

    public static async Task<int> Later(int number)
    {
        await Task.Yield();
        return number < 10 ? number : await Later(number / 10);
    }

    public static int Above(IEnumerable<int> numbers, int floor) => numbers.Count(number => number > floor);

    public static string Guarded(string? text)
    {
        lock (Gate)
        {
            return text?.Trim() ?? "none";
        }
    }

    public static int Parsed(string text)
    {
        try
        {
            return int.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (FormatException) when (text.Length > 3)
        {
            return -1;
        }
        catch (FormatException)
        {
            return -2;
        }
        finally
        {
            Count++;
        }
    }

    public static int Count { get; private set; }

    public static long Lines(string text)
    {
        using var reader = new StringReader(text);
        long lines = 0;
        while (reader.ReadLine() is not null)
        {
            lines++;
        }
        return lines;
    }

    public static bool Magic(int number) => number == 123_456_789;

    public static bool Wide(long number) => number > 5_000_000_000L;

    public static bool Before(int first, int second) => first < second;

    private static readonly byte[] Header = [0xCA, 0xFE];

    // A byte array's element is loaded by ldelem.u1, widened to an int on the stack.
    public static bool Headed(byte[] bytes) => bytes[1] == Header[1];

    public static bool Word(string text) => text == "proptastic";

    public static bool NotWord(string text) => text != "other";

    // The one-argument Equals is the call a rewrite replaces, so the sample makes it.
#pragma warning disable CA1309
    public static bool Same(string text) => text.Equals("same");
#pragma warning restore CA1309

    public static T First<T>(IReadOnlyList<T> items, T otherwise) => items.Count > 0 ? items[0] : otherwise;
}

/// <summary>A record, whose members the compiler writes.</summary>
public sealed record Point(int X, int Y)
{
    public bool Diagonal => X == Y;
}

/// <summary>A generic type, compiled over object by the check.</summary>
public sealed class Box<T>(T value) where T : class
{
    public T? Or(T? other) => value ?? other;
}
