using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Player;

namespace QuietBlocks.Tests
{
    public class PlayerCompileTests
    {
        // В редакторе и тестах определены UNITY_EDITOR и UNITY_INCLUDE_TESTS, поэтому код,
        // спрятанный под них по ошибке, ломает только сборку. Здесь компилируется код игрока
        [Test]
        public void ScriptsCompileWithoutEditorAndTestDefines()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var settings = new ScriptCompilationSettings
            {
                target = target,
                group = BuildPipeline.GetBuildTargetGroup(target),
                options = ScriptCompilationOptions.None,
            };

            var result = PlayerBuildInterface.CompilePlayerScripts(settings, Path.Combine("Temp", "PlayerCompile"));

            Assert.That(result.assemblies, Does.Contain("QuietBlocks.Game.dll"));
        }
    }
}
