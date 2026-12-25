// Code under test, as a game's own assembly is: a counter with no lock at all, and two books a
// move locks in the order it's given them. The tests reference it, so the editor's compile gives
// it switch points.
namespace Races
{
    public sealed class Counter
    {
        private int count;

        public void Increment()
        {
            count = count + 1;
        }

        public int Count => count;

        public override bool Equals(object obj) => obj is Counter counter && counter.count == count;

        public override int GetHashCode() => count;

        public override string ToString() => $"count {count}";
    }

    public sealed class Transfers
    {
        private readonly object london = new object();
        private readonly object newYork = new object();
        private long moved;

        public void Move(bool fromLondon)
        {
            var first = fromLondon ? london : newYork;
            var second = fromLondon ? newYork : london;
            lock (first)
            {
                lock (second)
                {
                    moved++;
                }
            }
        }

        public long Moved => moved;
    }
}
