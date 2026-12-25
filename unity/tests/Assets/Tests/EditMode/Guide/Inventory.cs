using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Tests.Guide
{
    // snippet: unity-inventory
    /// <summary>A bag of one item, kept in stacks of at most 99.</summary>
    public class Inventory
    {
        public const int StackSize = 99;

        private readonly List<int> stacks = new List<int>();

        public void Add(int count)
        {
            var last = stacks.Count - 1;
            if (last >= 0 && stacks[last] + count <= StackSize)
            {
                stacks[last] += count;
            }
            else
            {
                stacks.Add(Math.Min(count, StackSize));
            }
        }

        public int Total => stacks.Sum();
    }
    // end snippet
}
