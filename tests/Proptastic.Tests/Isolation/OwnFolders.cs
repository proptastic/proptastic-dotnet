using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Proptastic.Running;
using Xunit.v3;

[assembly: Proptastic.Tests.Isolation.OwnFolders]

namespace Proptastic.Tests.Isolation;

/// <summary>
/// Gives every test folders of its own for what proptastic writes and reads back: saved
/// counterexamples now, and the corpus. When the tests shared one, what an earlier run left was
/// read back, a saved counterexample replayed first, and a run against a broken copy of the code,
/// mutastic's, left inputs that failed the next run of the real code. The folders are set as a
/// settings scope (<see cref="Settings.Within"/>), not in the process's environment, so tests
/// running at once each have their own.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class OwnFoldersAttribute : BeforeAfterTestAttribute
{
    private static readonly AsyncLocal<Own?> Current = new();

    public override void Before(MethodInfo methodUnderTest, IXunitTest test) => Current.Value = Own.Start();

    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        Current.Value?.Dispose();
        Current.Value = null;
    }

    /// <summary>
    /// Folders of their own for what follows, until disposed: for a test that checks more than one
    /// property under one name, so the second doesn't replay what the first saved.
    /// </summary>
    internal static IDisposable Fresh() => Own.Start();

    /// <summary>A temporary folder, <c>run/</c> in it for saved counterexamples and <c>corpus/</c> for the corpus, as settings for what follows.</summary>
    private sealed class Own : IDisposable
    {
        private readonly string folder;
        private readonly IDisposable scope;

        private Own(string folder, IDisposable scope) => (this.folder, this.scope) = (folder, scope);

        internal static Own Start()
        {
            var folder = Directory.CreateTempSubdirectory("proptastic-test").FullName;
            var settings = new Dictionary<string, string>
            {
                ["PROPTASTIC_DIR"] = Path.Combine(folder, "run"),
                ["PROPTASTIC_CORPUS"] = Path.Combine(folder, "corpus"),
            };
            return new Own(folder, Settings.Within(settings));
        }

        public void Dispose()
        {
            scope.Dispose();
            Directory.Delete(folder, recursive: true);
        }
    }
}
