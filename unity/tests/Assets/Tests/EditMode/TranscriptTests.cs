using System;
using System.IO;
using NUnit.Framework;
using Proptastic.Tests.Builds;
using UnityEngine;

namespace Proptastic.Tests
{
    /// <summary>
    /// The library's .NET Standard 2.1 build in Unity, on the editor's Mono or a player's IL2CPP, held to the transcript
    /// .NET 10's build writes (tests/Proptastic.Tests/Builds): the same draws, shrinks, failures,
    /// events, manifest and model JSON.
    /// </summary>
    public class TranscriptTests
    {
        [Test]
        public void Unity_draws_shrinks_and_writes_as_the_transcript_says()
        {
            var written = Transcript.Write();
            var wanted = Transcript.Read(Shared.File("transcript.txt"));
            if (written != wanted)
            {
                var mine = Path.Combine(Application.dataPath, "..", "transcript-unity.txt");
                File.WriteAllText(mine, written);
                Assert.Fail("Unity's transcript differs from transcript.txt, first at\n" + FirstDifference(wanted, written)
                    + "\nread the diff with " + Path.GetFullPath(mine));
            }
        }

        /// <summary>The first line <paramref name="written"/> differs from <paramref name="wanted"/> at, the one and the other.</summary>
        private static string FirstDifference(string wanted, string written)
        {
            var wantedLines = wanted.Split('\n');
            var writtenLines = written.Split('\n');
            for (var line = 0; line < Math.Max(wantedLines.Length, writtenLines.Length); line++)
            {
                var want = line < wantedLines.Length ? wantedLines[line] : "(nothing)";
                var wrote = line < writtenLines.Length ? writtenLines[line] : "(nothing)";
                if (want != wrote)
                {
                    return $"line {line + 1}: wanted\n  {want}\nwrote\n  {wrote}";
                }
            }
            return "no line";
        }
    }
}
