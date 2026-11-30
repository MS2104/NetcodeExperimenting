using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// One-click builds: Windows client + Ubuntu (Linux x64) dedicated server.
/// Menu: Build > Build All / Windows Client / Ubuntu Server.
/// Batchmode: Unity -batchmode -quit -projectPath . -executeMethod BuildAll.BuildEverythingCli
/// Output goes to <project>/Builds/WindowsClientBuild and <project>/Builds/UbuntuServerBuild.
/// </summary>
public static class BuildAll
{
    const string ProductExe = "NetcodeExperimenting";
    const string WindowsFolder = "WindowsClientBuild";
    const string ServerFolder = "UbuntuServerBuild";

    static string BuildsRoot => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds");

    [MenuItem("Build/Build All (Windows Client + Ubuntu Server)")]
    public static void BuildEverything()
    {
        // Run client first, then server. Restore the user's active target afterwards.
        var prevTarget = EditorUserBuildSettings.activeBuildTarget;
        var prevGroup = BuildPipeline.GetBuildTargetGroup(prevTarget);
        var prevSub = EditorUserBuildSettings.standaloneBuildSubtarget;
        try
        {
            bool ok = BuildWindowsClient() & BuildUbuntuServer();
            if (!ok) throw new BuildFailedException("One or more builds failed. See the Console.");
            EditorUtility.RevealInFinder(BuildsRoot);
        }
        finally
        {
            EditorUserBuildSettings.standaloneBuildSubtarget = prevSub;
            if (EditorUserBuildSettings.activeBuildTarget != prevTarget)
                EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.FromBuildTargetGroup(prevGroup), prevTarget);
        }
    }

    [MenuItem("Build/Windows Client")]
    public static bool BuildWindowsClient() =>
        Run(WindowsFolder, ProductExe + ".exe", BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player);

    [MenuItem("Build/Ubuntu Server")]
    public static bool BuildUbuntuServer() =>
        Run(ServerFolder, ProductExe + ".x86_64", BuildTarget.StandaloneLinux64, StandaloneBuildSubtarget.Server);

    // Batchmode entry point: exits with non-zero code on failure.
    public static void BuildEverythingCli()
    {
        bool ok = BuildWindowsClient() & BuildUbuntuServer();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Run(string folder, string exeName, BuildTarget target, StandaloneBuildSubtarget subtarget)
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[BuildAll] No enabled scenes in Build Settings.");
            return false;
        }

        string outDir = Path.Combine(BuildsRoot, folder);
        // Clean so stale files from previous builds don't linger.
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        EditorUserBuildSettings.standaloneBuildSubtarget = subtarget;

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(outDir, exeName),
            target = target,
            subtarget = (int)subtarget,
            options = BuildOptions.None
        };

        Debug.Log($"[BuildAll] Building {folder} -> {options.locationPathName}");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[BuildAll] {folder} succeeded: {summary.totalSize / (1024 * 1024)} MB in {summary.totalTime:mm\\:ss}");
            return true;
        }
        Debug.LogError($"[BuildAll] {folder} FAILED: {summary.result} ({summary.totalErrors} errors)");
        return false;
    }
}
