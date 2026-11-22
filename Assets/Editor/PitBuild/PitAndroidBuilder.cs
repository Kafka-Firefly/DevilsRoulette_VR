using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Batch entry point that produces a Quest-ready APK.</summary>
public static class PitAndroidBuilder
{
    private const string ApkPath = "Builds/ThePit.apk";
    private const string StagingApkPath = "Builds/ThePit.building.apk";

    public static void BuildApk()
    {
        try
        {
            // OpenXR build validation reads the selected build target to resolve
            // Android-only Meta Quest features. Switch before starting the build so
            // that validation does not query the Standalone feature set and null out.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("Could not switch the active build target to Android.");

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.tus.devilsroulette.thepit");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.bundleVersionCode = 2;
            // Quest 2 and 3 run Android 12L (API 32) on current Horizon OS, so keep the floor low
            // enough that the APK installs on any headset in the lab.
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;

            // Vulkan first, GLES3 as a fallback: a Vulkan-only build fails to start
            // outright on drivers that do not expose the extensions OpenXR needs.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[]
            {
                UnityEngine.Rendering.GraphicsDeviceType.Vulkan,
                UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3,
            });

            EditorUserBuildSettings.buildAppBundle = false;

            // Build to a separate file so a failed build never deletes the last usable APK.
            string outputDirectory = System.IO.Path.GetDirectoryName(ApkPath);
            if (!string.IsNullOrEmpty(outputDirectory))
                System.IO.Directory.CreateDirectory(outputDirectory);
            if (System.IO.File.Exists(StagingApkPath))
                System.IO.File.Delete(StagingApkPath);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/ThePit.unity" },
                locationPathName = StagingApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            // Unity 6.3.28f1's bundled OpenXR MetaQuestFeature validator can throw
            // a NullReferenceException during preprocessing while BuildPipeline
            // still completes and writes a valid APK. Treat the build result as
            // authoritative, then require a substantial staged APK before replacing
            // the last known-good artifact. Keep the warning counts visible in logs.
            bool buildSucceeded = summary.result == BuildResult.Succeeded;

            if (buildSucceeded)
            {
                var stagedApk = new System.IO.FileInfo(StagingApkPath);
                if (!stagedApk.Exists || stagedApk.Length < 1024 * 1024)
                    throw new System.IO.IOException("Unity reported success but the staged APK is missing or unexpectedly small.");

                if (System.IO.File.Exists(ApkPath))
                    System.IO.File.Replace(StagingApkPath, ApkPath, null);
                else
                    System.IO.File.Move(StagingApkPath, ApkPath);
            }
            else if (System.IO.File.Exists(StagingApkPath))
            {
                System.IO.File.Delete(StagingApkPath);
            }

            Debug.Log(string.Format("[PitBuild] {0} size={1} errors={2} warnings={3} time={4} output={5}",
                summary.result, summary.totalSize, summary.totalErrors, summary.totalWarnings, summary.totalTime,
                buildSucceeded ? ApkPath : "previous APK preserved"));

            EditorApplication.Exit(buildSucceeded ? 0 : 1);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(2);
        }
    }
}
