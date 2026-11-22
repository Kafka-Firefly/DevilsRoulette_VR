using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class PitWindowsBuilder
{
    private const string OutPath = "Builds/Windows/ThePit.exe";

    public static void BuildWindows()
    {
        try
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64 &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Could not switch the active build target to Windows Standalone.");

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.tus.devilsroulette.thepit");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/ThePit.unity" },
                locationPathName = OutPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log(string.Format("[PitWin] {0} size={1} errors={2} warnings={3} time={4}",
                summary.result, summary.totalSize, summary.totalErrors, summary.totalWarnings, summary.totalTime));
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(2);
        }
    }
}
