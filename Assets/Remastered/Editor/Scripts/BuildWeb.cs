using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the web player from the scenes in File > Build Profiles, leaving out the test levels.
// Needs Unity's Web Build Support module (Unity Hub > Installs > Add modules).
// From the menu: Koboto > Build Web. From the command line:
//   Unity.exe -batchmode -quit -projectPath <project> -buildTarget WebGL -executeMethod BuildWeb.BuildRelease -logFile build.log
// Output goes to Builds/Web (ignored by git). It has to be served by a web server: opening
// index.html from disk does not work. Koboto > Start Web Server does that (WebServer.cs).
public static class BuildWeb {

    const string OutputPath = "Builds/Web";
    const string Template = "PROJECT:Koboto"; // Assets/WebGLTemplates/Koboto

    [MenuItem("Koboto/Build Web (development)", priority = 2000)]
    public static void BuildDevelopment() {
        Build(BuildOptions.Development);
    }

    [MenuItem("Koboto/Build Web (release)", priority = 2001)]
    public static void BuildRelease() {
        Build(BuildOptions.None);
    }

    static void Build(BuildOptions options) {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL)) {
            Debug.LogError("[BuildWeb] Web Build Support is not installed. In Unity Hub: Installs > " + Application.unityVersion + " > Add modules.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        string template = PlayerSettings.WebGL.template;
        WebGLCompressionFormat compression = PlayerSettings.WebGL.compressionFormat;
        bool fallback = PlayerSettings.WebGL.decompressionFallback;
        bool succeeded = false;
        try {
            PlayerSettings.WebGL.template = Template;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            // The page unpacks the files itself if the host does not send the right headers.
            PlayerSettings.WebGL.decompressionFallback = true;

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled && !s.path.Contains("/Test/")).Select(s => s.path).ToArray(),
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = options,
            });
            BuildSummary summary = report.summary;
            succeeded = summary.result == BuildResult.Succeeded;
            Debug.Log("[BuildWeb] " + summary.result + ": " + summary.totalErrors + " errors, " + summary.totalWarnings
                + " warnings, " + (summary.totalSize / (1024 * 1024)) + " MB, " + summary.totalTime + " -> " + Path.GetFullPath(OutputPath));
        } finally {
            PlayerSettings.WebGL.template = template;
            PlayerSettings.WebGL.compressionFormat = compression;
            PlayerSettings.WebGL.decompressionFallback = fallback;
        }

        if (Application.isBatchMode && !succeeded) {
            EditorApplication.Exit(1);
        }
    }
}
