using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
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
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        Build(BuildTarget.Android, "Build/Android/BiometricsExample.apk");
    }

    [MenuItem("Biometrics Example/Export Android Project")]
    public static void ExportAndroid()
    {
        ExportAndroid(ScriptingImplementation.IL2CPP, AndroidArchitecture.ARM64, "Build/AndroidProject");
    }

    [MenuItem("Biometrics Example/Export Android Project (Mono)")]
    public static void ExportAndroidMono()
    {
        ExportAndroid(ScriptingImplementation.Mono2x, AndroidArchitecture.ARMv7, "Build/AndroidProjectMono");
    }

    static void ExportAndroid(ScriptingImplementation backend, AndroidArchitecture architecture, string path)
    {
        var target = NamedBuildTarget.Android;
        var previous = PlayerSettings.GetScriptingBackend(target);
        var previousArchitectures = PlayerSettings.Android.targetArchitectures;
        var exporting = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        var previousStripping = PlayerSettings.GetManagedStrippingLevel(target);
        var stripped = Enum.TryParse(Environment.GetEnvironmentVariable("BIOMETRICS_EXAMPLE_STRIPPING"), out ManagedStrippingLevel level);
        try
        {
            PlayerSettings.SetScriptingBackend(target, backend);
            PlayerSettings.Android.targetArchitectures = architecture;
            if (stripped)
            {
                PlayerSettings.SetManagedStrippingLevel(target, level);
                path += "-" + level;
            }
            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
            Build(BuildTarget.Android, path);
        }
        finally
        {
            EditorUserBuildSettings.exportAsGoogleAndroidProject = exporting;
            PlayerSettings.SetScriptingBackend(target, previous);
            PlayerSettings.Android.targetArchitectures = previousArchitectures;
            if (stripped) PlayerSettings.SetManagedStrippingLevel(target, previousStripping);
        }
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
