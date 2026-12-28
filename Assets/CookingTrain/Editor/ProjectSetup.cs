using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>Puts the game scene in the build list and adds shortcuts to the menu bar.</summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        static ProjectSetup() => EditorApplication.delayCall += () => { if (System.IO.File.Exists(GameBuilder.ScenePath) && !EditorApplication.isPlayingOrWillChangePlaymode) AddSceneToBuild(); };

        /// <summary>Makes the game the first scene without disturbing any others in the list.</summary>
        public static void AddSceneToBuild()
        {
            if (!PlayerSettings.runInBackground) PlayerSettings.runInBackground = true; // the host must keep simulating when unfocused
            var list = EditorBuildSettings.scenes.ToList(); if (list.Count > 0 && list[0].path == GameBuilder.ScenePath && list[0].enabled) return;
            list.RemoveAll(s => s.path == GameBuilder.ScenePath); list.Insert(0, new EditorBuildSettingsScene(GameBuilder.ScenePath, true)); EditorBuildSettings.scenes = list.ToArray();
        }

        [MenuItem("Cooking Train/Open Game Scene", priority = 0)] static void Open() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(GameBuilder.ScenePath); }

        [MenuItem("Cooking Train/Build Windows Game", priority = 1)] public static void BuildWindows() => MakeBuild("Builds/CookingTrain/CookingTrain.exe", BuildOptions.None);
        public static void BuildTest() => MakeBuild("Builds/Test/CookingTrain.exe", BuildOptions.Development);

        public static void RebuildAndBuildTest() { GameBuilder.Build(); BuildTest(); }

        static void MakeBuild(string path, BuildOptions options)
        {
            // Direct3D 12 crashes while the game shuts down on some machines, and nothing here needs it.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            AddSceneToBuild(); var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { GameBuilder.ScenePath }, locationPathName = path, target = BuildTarget.StandaloneWindows64, options = options });
            Debug.Log($"Build {r.summary.result}: {r.summary.totalErrors} errors, {r.summary.outputPath}"); if (r.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1); else if (!Application.isBatchMode) EditorUtility.RevealInFinder(path);
        }
    }
}
