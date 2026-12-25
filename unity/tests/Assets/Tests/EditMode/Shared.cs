using System.IO;
using UnityEngine;

namespace Proptastic.Tests
{
    /// <summary>
    /// What the tests share with the library's own, the transcript and the contract, which
    /// scripts/unity.sh copies into StreamingAssets, where the editor and a player both find them.
    /// </summary>
    public static class Shared
    {
        /// <summary>The shared file named <paramref name="name"/>.</summary>
        public static string File(string name) => Path.Combine(Application.streamingAssetsPath, "Proptastic", name);
    }
}
