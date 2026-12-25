using System.Linq;
using NUnit.Framework;
using static Proptastic.Properties;

namespace Proptastic.Tests.Guide
{
    /// <summary>The Unity guide's property, which fails on purpose: GuideTests runs it.</summary>
    [Explicit("fails on purpose, for the Unity guide: GuideTests holds its failure")]
    // snippet: unity-property
    public class InventoryTests
    {
        [Test]
        public void Adding_keeps_every_item()
        {
            ForAll(Lists(Integers().AtLeast(1).AtMost(200))).Check(counts =>
            {
                var inventory = new Inventory();
                foreach (var count in counts)
                {
                    inventory.Add(count);
                }
                Assert.That(inventory.Total, Is.EqualTo(counts.Sum()));
            });
        }
    }
    // end snippet
}
