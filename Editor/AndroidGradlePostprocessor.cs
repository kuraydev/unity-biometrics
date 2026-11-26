#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

namespace Kuraydev.Biometrics.Editor
{
    internal sealed class AndroidGradlePostprocessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var root = Directory.GetParent(path)?.FullName;
            if (root == null) return;
            var propertiesPath = Path.Combine(root, "gradle.properties");
            if (!File.Exists(propertiesPath)) propertiesPath = Path.Combine(path, "gradle.properties");
            if (!File.Exists(propertiesPath)) return;
            var current = File.ReadAllText(propertiesPath);
            var updated = BuildFileEdits.EnsureAndroidX(current);
            if (updated != current) File.WriteAllText(propertiesPath, updated);
        }
    }
}
#endif
