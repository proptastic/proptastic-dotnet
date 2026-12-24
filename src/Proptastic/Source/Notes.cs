using System;
using System.Collections.Generic;
using Proptastic.Choices;
using Proptastic.Report;

namespace Proptastic;

/// <summary>The forms <c>WrittenAs(…)</c> says for the values a try draws, noted only as its pin line is written.</summary>
public sealed partial class Source
{
    /// <summary>Whether this source notes each form it's told, as it draws an input again for its pin line.</summary>
    private bool noting;

    private readonly List<Note> notes = [];

    /// <summary>The forms noted, in the order the values were drawn.</summary>
    internal IReadOnlyList<Note> Notes => notes;

    /// <summary>A source that reads <paramref name="choices"/> back and notes each form it's told.</summary>
    internal static Source Noting(IReadOnlyList<Choice> choices) => new() { replayed = choices, noting = true };

    /// <summary>
    /// Notes <paramref name="value"/> as <paramref name="form"/> writes it, while a pin line is
    /// written, and never on a try; a form that throws leaves it with no source form.
    /// </summary>
    internal void Note<T>(T value, Func<T, string> form)
    {
        if (!noting || value is null)
        {
            return;
        }
        notes.Add(new Note(value.GetType(), Shown.Of(value).Flat, Written(value, form)));
    }

    // A form is the test's own code: whatever it throws, the value has no source form, and the pin
    // line falls back as it does for any value without one (decision 95).
#pragma warning disable CA1031
    private static string? Written<T>(T value, Func<T, string> form)
    {
        try
        {
            return form(value);
        }
        catch (Exception)
        {
            return null;
        }
    }
#pragma warning restore CA1031
}
