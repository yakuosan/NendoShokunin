using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Nendo.EditorTools
{
    /// <summary>
    /// コマンドラインの WebGL ビルド（T-003）。
    /// tools/unity.sh -quit -executeMethod Nendo.EditorTools.BuildScript.BuildWebGL -buildOut &lt;フォルダ&gt;
    /// </summary>
    public static class BuildScript
    {
        public static void BuildWebGL()
        {
            string outDir = ArgValue("-buildOut") ?? Path.GetFullPath("build/webgl");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[BuildScript] result={s.result} size={s.totalSize} time={s.totalTime} out={outDir}");
            if (s.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }

        static string ArgValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }
            return null;
        }
    }
}
