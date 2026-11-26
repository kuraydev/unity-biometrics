using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#if UNITY_IOS
using System.IO;
using UnityEditor.iOS.Xcode;
#endif

namespace Kuraydev.Biometrics.Editor
{
    internal sealed class IosInfoPlistPostprocessor : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;
#if UNITY_IOS
            var plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
            if (!File.Exists(plistPath)) return;
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            var settings = BiometricsSettings.Find();
            var present = plist.root.values.ContainsKey(BuildFileEdits.FaceIdUsageKey);
            var text = BuildFileEdits.FaceIdUsageToInsert(
                settings == null || settings.AddFaceIdUsageDescription,
                settings == null ? null : settings.FaceIdUsageDescription,
                present);
            if (text == null) return;
            plist.root.SetString(BuildFileEdits.FaceIdUsageKey, text);
            plist.WriteToFile(plistPath);
#endif
        }
    }
}
