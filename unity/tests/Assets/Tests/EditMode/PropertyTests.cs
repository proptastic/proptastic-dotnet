using System.Linq;
using NUnit.Framework;
using static Proptastic.Properties;

namespace Proptastic.Tests
{
    /// <summary>A property in an EditMode test, as the Unity guide shows it, under NUnit's own assertions.</summary>
    public class PropertyTests
    {
        [Test]
        public void Reversing_twice_gives_the_list_back() =>
            ForAll(Lists(Integers())).Check(numbers => Assert.That(numbers.AsEnumerable().Reverse().Reverse(), Is.EqualTo(numbers)));

        [Test]
        public void A_failure_is_shrunk_and_pinned()
        {
            var failure = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Integers()).Seed(1).Check(number => Assert.That(number, Is.LessThan(100))));
            StringAssert.Contains("shrunk counterexample: number = 100\n", failure.Message);
            StringAssert.Contains("pin it: .Example(100)", failure.Message);
        }

        [Test]
        public void A_date_is_a_date_time_here()
        {
            var failure = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Dates()).Seed(1).Check(day => Assert.That(day.Year, Is.LessThan(2001))));
            StringAssert.Contains("shrunk counterexample: day = 2001-01-01T00:00\n", failure.Message);
        }

        [Test]
        public void A_string_literal_keeps_a_lone_surrogate_but_in_il2cpp()
        {
#if ENABLE_IL2CPP
            Assert.That((int)"\ud800"[0], Is.EqualTo(0xFFFD));
#else
            Assert.That((int)"\ud800"[0], Is.EqualTo(0xD800));
#endif
        }

        [Test]
        public void A_lone_surrogates_pin_replays_it()
        {
            // made as the test runs: the compiler folds a constant char joined to a literal into it
            var lone = "a" + new string((char)0xD800, 1) + "b";
            var drawn = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Elements(lone)).Seed(1).Check(text => Assert.That(text.IndexOf((char)0xD800), Is.EqualTo(-1))));
            StringAssert.Contains("shrunk counterexample: text = \"a\\ud800b\"\n", drawn.Message);
            StringAssert.Contains("pin it: .Example(\"a\" + new string(new[] { (char)0xD800 }) + \"b\")", drawn.Message);
            // the pin pasted back: a check that fails only on the lone surrogate fails on it again
            var pinned = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Strings()).Example("a" + new string(new[] { (char)0xD800 }) + "b").Seed(1).Check(text => Assert.That(text.IndexOf((char)0xD800), Is.EqualTo(-1))));
            StringAssert.EndsWith("  counterexample: text = \"a\\ud800b\"", pinned.Message);
        }

        [Test]
        public void A_type_integers_cant_draw_is_refused_naming_it()
        {
            var refused = Assert.Throws<System.NotSupportedException>(() => ForAll(Integers<System.DateTime>()).Check(_ => { }));
            Assert.That(
                refused.Message,
                Is.EqualTo("proptastic: Integers<DateTime>() can't draw a DateTime: it takes sbyte, byte, short, ushort, int, uint, long, ulong, nint and nuint."));
        }
    }
}
