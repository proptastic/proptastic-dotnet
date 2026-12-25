using NUnit.Framework;
using Races;
using static Proptastic.Properties;

namespace Proptastic.Tests
{
    /// <summary>
    /// Steps on threads in plain code, as the guide's races page has them: in the editor, where
    /// proptastic's post-processor gave the tests and the code under test switch points, they're
    /// found; a player's code isn't rewritten, and steps on threads refuse to run there.
    /// </summary>
    public class ThreadsTests
    {
        [Test]
        public void Steps_on_threads_know_the_editor_from_a_player()
        {
#if UNITY_EDITOR
            Assert.That(Proptastic.Stateful.Rewriting.InEditor(), Is.True);
#else
            Assert.That(Proptastic.Stateful.Rewriting.InEditor(), Is.False);
#endif
        }

        private const string PlayerRefusal =
            "proptastic: steps on threads need the editor: run Proptastic.Player.Tests in EditMode or PlayMode there. "
            + "A player's code never has switch points added.";

        [Test]
        public void A_lost_update_is_found()
        {
            var increments = Steps(() => new Counter()).Step("increment", counter => counter.Increment());
#if UNITY_EDITOR
            var failure = Assert.Throws<PropertyFailedException>(() => ForAll(increments).Threads(2).Seed(0x5eed).Check());
            StringAssert.Contains("paused before it writes Counter.count at Races.cs:", failure.Message);
#else
            var refused = Assert.Catch(() => ForAll(increments).Threads(2).Seed(0x5eed).Check());
            Assert.That(refused.Message, Is.EqualTo(PlayerRefusal));
#endif
        }

        [Test]
        public void A_deadlock_through_locks_names_the_fields()
        {
            var moves = Steps(() => new Transfers()).Step("move", Booleans(), (Transfers transfers, bool fromLondon) => transfers.Move(fromLondon));
#if UNITY_EDITOR
            var failure = Assert.Throws<PropertyFailedException>(() => ForAll(moves).Threads(2).Seed(0x5eed).Check());
            StringAssert.Contains("deadlock: thread 1 holds monitor of Transfers.", failure.Message);
#else
            var refused = Assert.Catch(() => ForAll(moves).Threads(2).Seed(0x5eed).Check());
            Assert.That(refused.Message, Is.EqualTo(PlayerRefusal));
#endif
        }
    }
}
