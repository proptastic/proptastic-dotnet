// The recursive guide's search tree, whose branches are told which keys are left.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Nested;

// snippet: nested-tree
public record Tree(Tree? Left, int Key, Tree? Right);
// end snippet

[FailsOnPurpose("recursive")]
public class SearchTreeTests
{
    static IEnumerable<int> Keys(Tree? tree) =>
        tree is null ? [] : [.. Keys(tree.Left), tree.Key, .. Keys(tree.Right)];

    // snippet: nested-remove
    static Tree? Remove(Tree? tree, int key)
    {
        if (tree is null)
        {
            return tree;
        }
        if (key < tree.Key)
        {
            return tree with { Left = Remove(tree.Left, key) };
        }
        if (key > tree.Key)
        {
            return tree with { Right = Remove(tree.Right, key) };
        }
        return tree.Left ?? tree.Right; // loses the right
    }
    // end snippet

    // snippet: nested-told
    public record KeysLeft(int Low, int High);

    static readonly Domain<Tree?> Trees = // the top may hold any key
        Recursive<KeysLeft, Tree?>(new KeysLeft(0, 9), Branch);

    static Domain<Tree?> Branch(
        KeysLeft keys, // the ones left for this branch
        Func<KeysLeft, Domain<Tree?>> inner) =>
        Domain(source =>
        {
            if (keys.Low > keys.High || !source.Draw(Booleans()))
            {
                return null;
            }
            int key = source.Draw(Integers().AtLeast(keys.Low).AtMost(keys.High));
            var left = source.Draw(inner(new KeysLeft(keys.Low, key - 1)));
            var right = source.Draw(inner(new KeysLeft(key + 1, keys.High)));
            return new Tree(left, key, right);
        });
    // end snippet

    // snippet: nested-only-that-key
    [Fact]
    public void RemovingAKeyKeepsTheOthers()
    {
        ForAll(Trees, Integers().AtLeast(0).AtMost(9))
            .Tries(1_000)
            .Check((tree, key) =>
            {
                var others = Keys(tree).Where(each => each != key).ToList();
                Assert.Equal(others, Keys(Remove(tree, key)).ToList());
            });
    }
    // end snippet
}
