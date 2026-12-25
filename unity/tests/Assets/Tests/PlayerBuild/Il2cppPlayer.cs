using UnityEditor;
using UnityEditor.Build;
using UnityEditor.TestTools;

[assembly: TestPlayerBuildModifier(typeof(Proptastic.Tests.Il2cppPlayer))]

namespace Proptastic.Tests
{
    /// <summary>
    /// The player the tests run in when they're run on a standalone platform: built with IL2CPP,
    /// as a shipped game is, so what ahead-of-time compiling and stripping do to proptastic shows,
    /// with the stack's file and line numbers kept.
    /// </summary>
    public class Il2cppPlayer : ITestPlayerBuildModifier
    {
        /// <summary>Builds the test player with IL2CPP.</summary>
        public BuildPlayerOptions ModifyOptions(BuildPlayerOptions playerOptions)
        {
            var target = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(playerOptions.target));
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            // a failure's ↳ line and location need the stack's file and line, which IL2CPP
            // leaves out unless asked
            PlayerSettings.SetIl2CppStacktraceInformation(target, Il2CppStacktraceInformation.MethodFileLineNumber);
            return playerOptions;
        }
    }
}
