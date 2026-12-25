using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the Windows player from the scenes in File > Build Profiles (EditorBuildSettings).
// From the menu: Koboto > Build Windows. From the command line:
//   Unity.exe -batchmode -quit -projectPath <project> -executeMethod BuildWindows.BuildDevelopment -logFile build.log
// Output goes to Builds/Windows (ignored by git).
public static class BuildWindows {

    const string OutputPath = "Builds/Windows/Koboto.exe";

    [MenuItem("Koboto/Build Windows (development)", priority = 2005)]
    public static void BuildDevelopment() {
        Build(BuildOptions.Development);
    }

    [MenuItem("Koboto/Build Windows (release)", priority = 2006)]
    public static void BuildRelease() {
        Build(BuildOptions.None);
    }

    static void Build(BuildOptions options) {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

        var buildOptions = new BuildPlayerOptions {
            scenes = scenes,
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = options,
        };

        BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
        BuildSummary summary = report.summary;
        Debug.Log("[BuildWindows] " + summary.result + ": " + summary.totalErrors + " errors, " + summary.totalWarnings
            + " warnings, " + (summary.totalSize / (1024 * 1024)) + " MB, " + summary.totalTime + " -> " + Path.GetFullPath(OutputPath));

        if (Application.isBatchMode && summary.result != BuildResult.Succeeded) {
            EditorApplication.Exit(1);
        }
    }
}
