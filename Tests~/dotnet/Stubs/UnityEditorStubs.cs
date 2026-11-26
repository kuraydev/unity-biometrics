using System.Collections.Generic;

namespace UnityEditor
{
    public enum BuildTarget
    {
        StandaloneOSX = 2,
        iOS = 9,
        Android = 13
    }

    public static class AssetDatabase
    {
        public static string[] FindAssets(string filter) => new string[0];
        public static string GUIDToAssetPath(string guid) => "";
        public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object => null;
    }
}

namespace UnityEditor.Build
{
    public interface IOrderedCallback
    {
        int callbackOrder { get; }
    }

    public interface IPostprocessBuildWithReport : IOrderedCallback
    {
        void OnPostprocessBuild(Reporting.BuildReport report);
    }
}

namespace UnityEditor.Build.Reporting
{
    public struct BuildSummary
    {
        public BuildTarget platform { get; set; }
        public string outputPath { get; set; }
    }

    public class BuildReport : UnityEngine.Object
    {
        public BuildSummary summary { get; set; }
    }
}

namespace UnityEditor.Android
{
    public interface IPostGenerateGradleAndroidProject : Build.IOrderedCallback
    {
        void OnPostGenerateGradleAndroidProject(string path);
    }
}

namespace UnityEditor.iOS.Xcode
{
    public class PlistElement
    {
    }

    public class PlistElementDict : PlistElement
    {
        public IDictionary<string, PlistElement> values { get; } = new Dictionary<string, PlistElement>();

        public void SetString(string key, string val)
        {
            values[key] = new PlistElement();
        }
    }

    public class PlistDocument
    {
        public PlistElementDict root = new PlistElementDict();

        public void ReadFromFile(string path)
        {
        }

        public void WriteToFile(string path)
        {
        }
    }
}
