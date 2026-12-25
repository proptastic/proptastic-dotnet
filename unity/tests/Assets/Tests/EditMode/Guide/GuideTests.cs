using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Proptastic.Tests.Guide
{
    /// <summary>
    /// What the Unity guide shows a property print as it fails, held to unity/tests/captures,
    /// which the docs export beside .NET's captures. A run writes what it printed to
    /// <c>captured/</c>, which scripts/unity.sh copies back to unity/tests/results.
    /// </summary>
    public class GuideTests
    {
        [Test]
        public void The_guides_failure_is_what_it_shows()
        {
            // the seed the docs' .NET captures run with, and a folder of its own, so no counterexample
            // an earlier run saved is replayed
            System.Environment.SetEnvironmentVariable("PROPTASTIC_SEED", "0x5eed");
            var folder = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid().ToString("N"));
            System.Environment.SetEnvironmentVariable("PROPTASTIC_DIR", folder);
            PropertyFailedException failure;
            try
            {
                failure = Assert.Throws<PropertyFailedException>(() => new InventoryTests().Adding_keeps_every_item());
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("PROPTASTIC_SEED", null);
                System.Environment.SetEnvironmentVariable("PROPTASTIC_DIR", null);
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            var printed = failure.Message.Replace("\r\n", "\n");
            var captured = Path.Combine(Application.dataPath, "..", "captured");
            Directory.CreateDirectory(captured);
            File.WriteAllText(Path.Combine(captured, "inventory.txt"), printed);
            Assert.That(printed, Is.EqualTo(File.ReadAllText(Shared.File("captures/inventory.txt")).Replace("\r\n", "\n")));
        }
    }
}
