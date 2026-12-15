using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds a standalone Windows copy of the game so it can be played (and
/// submitted) without opening the Unity editor.
///
/// Menu:  Tools > Platformer > Build Windows Player
/// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildWindowsBatch
/// </summary>
public static class BuildScript
{
    private const string OutputFolder = "Builds";
    private const string ExecutableName = "RunJumpPrince.exe";

    [MenuItem("Tools/Platformer/Build Windows Player")]
    public static void BuildFromMenu()
    {
        BuildReport report = BuildWindows();
        if (report == null) return;

        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build] Windows player written to " +
                      $"{Path.GetFullPath(Path.Combine(OutputFolder, ExecutableName))} " +
                      $"({report.summary.totalSize / (1024 * 1024)} MB)");
        }
        else
        {
            Debug.LogError($"[Build] Windows build {report.summary.result} with "
                           + $"{report.summary.totalErrors} error(s).");
        }
    }

    /// <summary>Head-less entry point. Fails the process on a build error.</summary>
    public static void BuildWindowsBatch()
    {
        BuildReport report = BuildWindows();
        if (report == null || report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[Build] Windows build failed.");
            EditorApplication.Exit(1);
            return;
        }
        EditorApplication.Exit(0);
    }

    private static BuildReport BuildWindows()
    {
        if (EditorBuildSettings.scenes.Length == 0 ||
            !EditorBuildSettings.scenes[0].enabled)
        {
            Debug.LogError("[Build] No enabled scene in the build settings. "
                           + "Run 'Tools > Platformer > Build Everything' first.");
            return null;
        }

        Directory.CreateDirectory(OutputFolder);

        string[] scenes = new string[EditorBuildSettings.scenes.Length];
        for (int i = 0; i < scenes.Length; i++) scenes[i] = EditorBuildSettings.scenes[i].path;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(OutputFolder, ExecutableName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        return BuildPipeline.BuildPlayer(options);
    }
}
