using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Files;
using Proptastic.Report;
using Proptastic.Stateful;

namespace Proptastic.Running;

/// <summary>The examples a property pins and the corpus it saved: each run first, before the random tries.</summary>
internal sealed partial class Run
{
    /// <summary>Whether <paramref name="entry"/> draws as it was found: each of its choices in order, under the bound it was found with, none left over, and no filter rejecting it.</summary>
    private bool Decodes(Entry entry)
    {
        var source = Source.Replay(entry.Choices.Choices);
        try
        {
            asked.Draw(source);
        }
        catch (Exception undrawn) when (undrawn is not OutOfMemoryException)
        {
            return false;
        }
        return source.Rejected is null && source.Typed.Choices.SequenceEqual(entry.Choices.Choices);
    }

    private static IReadOnlyList<Entry> Entries(Keeping? keeping) => keeping?.Entries() ?? [];

    /// <summary>The counterexample the last run saved, first: it fails the property again, or it goes.</summary>
    private void SavedPasses(Keeping? keeping, Telling telling)
    {
        if (keeping?.Saved() is not { } saved)
        {
            return;
        }
        if (Tried(Source.Spanned(saved.Choices.Choices)) is { } failed)
        {
            savedUnder = saved.Tzdb;
            throw Reporting(failed, new Found(null, saved.Seed) { By = FoundBy.Kept }, (keeping, telling), (0, 0, false));
        }
        keeping.Passed();
    }

    private void ExamplesPass(Telling telling)
    {
        for (var place = 0; place < asked.Examples.Count; place++)
        {
            var example = asked.Examples[place];
            var thrown = Attempt(example.Values);
            if (thrown is null)
            {
                // an example is among the tries a model's outcomes are counted over
                asked.Following?.Counted();
            }
            else if (thrown is not Rejection)
            {
                var via = example.Via is { } text ? $" (via {Escaping.Quoted(text)})" : "";
                var header = $"{asked.Shown} failed on example {place + 1} of {asked.Examples.Count}{via}";
                var traced = thrown as Traced;
                var counterexample = traced?.Trace.Text() ?? Counterexample(example.Values);
                var rendered = Block.Of(header, [new(traced is null ? "counterexample" : "steps", counterexample)], [], Settings.Width());
                telling.ExampleFailed(place + 1, (example.Values, thrown), new Said(rendered, counterexample, [], null, null));
                throw Failed(Agent.Shown(Led(rendered, thrown), "a pinned example failed"), thrown);
            }
        }
    }
}
