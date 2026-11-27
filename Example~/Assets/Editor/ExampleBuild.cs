using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class ExampleBuild
{
    [MenuItem("Biometrics Example/Build iOS")]
    public static void BuildIOS()
    {
        var team = Environment.GetEnvironmentVariable("BIOMETRICS_EXAMPLE_TEAM");
        if (!string.IsNullOrEmpty(team))
        {
            PlayerSettings.iOS.appleDeveloperTeamID = team;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        }
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        Build(BuildTarget.iOS, "Build/iOS");
    }

    [MenuItem("Biometrics Example/Build Android")]
    public static void BuildAndroid()
    {
        Build(BuildTarget.Android, "Build/Android/BiometricsExample.apk");
    }

    static void Build(BuildTarget target, string path)
    {
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = path,
            target = target,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("Build failed: " + report.summary.result);
        }
    }
}
