using System;

namespace Kuraydev.Biometrics.Editor
{
    internal static class BuildFileEdits
    {
        public const string FaceIdUsageKey = "NSFaceIDUsageDescription";
        const string AndroidXProperty = "android.useAndroidX";

        public static string FaceIdUsageToInsert(bool addDescription, string configured, bool alreadyPresent)
        {
            if (!addDescription || alreadyPresent) return null;
            return string.IsNullOrWhiteSpace(configured) ? BiometricsSettings.DefaultFaceIdUsageDescription : configured;
        }

        public static string EnsureAndroidX(string gradleProperties)
        {
            var content = gradleProperties ?? "";
            foreach (var rawLine in content.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.StartsWith(AndroidXProperty, StringComparison.Ordinal))
                {
                    var rest = line.Substring(AndroidXProperty.Length).TrimStart();
                    if (rest.StartsWith("=", StringComparison.Ordinal) || rest.StartsWith(":", StringComparison.Ordinal))
                    {
                        return content;
                    }
                }
            }
            var separator = content.Length == 0 || content.EndsWith("\n", StringComparison.Ordinal) ? "" : "\n";
            return content + separator + AndroidXProperty + "=true\n";
        }
    }
}
