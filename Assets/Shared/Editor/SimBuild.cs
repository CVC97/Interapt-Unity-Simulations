using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;


// Web builds of the simulations, one build profile and one output folder per simulation:
//   Precession → Build web version   (menu; the same as File → Build Profiles → Web - Precession - Release → Build)
//   Unity -batchmode -nographics -projectPath . -executeMethod SimBuild.BuildPrecessionFromCommandLine -logFile build.log
//   Inertia → Build web version      (Web - Inertia - Release; SimBuild.BuildInertiaFromCommandLine)
//   (only while the editor is closed: project lock)
// Output Builds/<Name>Web (the folder name gives <Name>Web.loader.js, …), then Tools/package-web-build.sh <Name>.
// The profile sets gzip with decompression fallback: neither GitHub nor the university's Apache send Content-Encoding.
// Exits with 0 on success, 1 otherwise. A new simulation adds a profile, a pair of methods and a menu item here.
public static class SimBuild {
    private const string PrecessionProfile = "Assets/Settings/Build Profiles/Web - Precession - Release.asset";
    private const string PrecessionOutput = "Builds/PrecessionWeb";
    private const string InertiaProfile = "Assets/Settings/Build Profiles/Web - Inertia - Release.asset";
    private const string InertiaOutput = "Builds/InertiaWeb";


    [MenuItem("Precession/Build web version")]
    public static void BuildPrecessionFromMenu() => Build(PrecessionProfile, PrecessionOutput);

    public static void BuildPrecessionFromCommandLine() {
        EditorApplication.Exit(Build(PrecessionProfile, PrecessionOutput) ? 0 : 1);
    }


    [MenuItem("Inertia/Build web version")]
    public static void BuildInertiaFromMenu() => Build(InertiaProfile, InertiaOutput);

    public static void BuildInertiaFromCommandLine() {
        EditorApplication.Exit(Build(InertiaProfile, InertiaOutput) ? 0 : 1);
    }


    private static bool Build(string profilePath, string outputPath) {
        var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(profilePath);
        if (profile == null) {
            Debug.LogError($"SimBuild: build profile not found: {profilePath}");
            return false;
        }
        BuildProfile.SetActiveBuildProfile(profile);
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions {
            buildProfile = profile,
            locationPathName = outputPath,
            options = BuildOptions.None,
        });
        BuildSummary summary = report.summary;
        Debug.Log($"SimBuild: {summary.result}, {summary.totalErrors} errors, {summary.totalSize / (1024 * 1024)} MB, " +
                  $"{summary.totalTime.TotalMinutes:0.0} min → {outputPath}");
        return summary.result == BuildResult.Succeeded;
    }
}
