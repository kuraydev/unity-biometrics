using Kuraydev.Biometrics.Editor;
using NUnit.Framework;

namespace Kuraydev.Biometrics.Tests
{
    public class BuildFileEditsTests
    {
        [Test]
        public void AddsAndroidXWhenMissing()
        {
            Assert.AreEqual("org.gradle.parallel=true\nandroid.useAndroidX=true\n", BuildFileEdits.EnsureAndroidX("org.gradle.parallel=true"));
            Assert.AreEqual("android.useAndroidX=true\n", BuildFileEdits.EnsureAndroidX(""));
            Assert.AreEqual("android.useAndroidX=true\n", BuildFileEdits.EnsureAndroidX(null));
        }

        [Test]
        public void KeepsAnExistingAndroidXSetting()
        {
            const string existing = "a=b\nandroid.useAndroidX = true\n";
            Assert.AreEqual(existing, BuildFileEdits.EnsureAndroidX(existing));
            const string disabled = "android.useAndroidX=false\n";
            Assert.AreEqual(disabled, BuildFileEdits.EnsureAndroidX(disabled));
        }

        [Test]
        public void SimilarPropertyNamesDoNotCount()
        {
            Assert.AreEqual("android.useAndroidXSomething=true\nandroid.useAndroidX=true\n", BuildFileEdits.EnsureAndroidX("android.useAndroidXSomething=true\n"));
        }

        [Test]
        public void FaceIdUsageIsInsertedOnlyWhenMissingAndEnabled()
        {
            Assert.AreEqual("Custom", BuildFileEdits.FaceIdUsageToInsert(true, "Custom", false));
            Assert.AreEqual(BiometricsSettings.DefaultFaceIdUsageDescription, BuildFileEdits.FaceIdUsageToInsert(true, " ", false));
            Assert.AreEqual(BiometricsSettings.DefaultFaceIdUsageDescription, BuildFileEdits.FaceIdUsageToInsert(true, null, false));
            Assert.IsNull(BuildFileEdits.FaceIdUsageToInsert(true, "Custom", true));
            Assert.IsNull(BuildFileEdits.FaceIdUsageToInsert(false, "Custom", false));
        }
    }
}
