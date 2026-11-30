using NUnit.Framework;

namespace UnityBiometrics.Tests
{
    public class MappingTests
    {
        [Test]
        public void AvailableResultDropsTheReason()
        {
            var availability = BiometricsMapping.NormalizeAvailability(new NativeAvailability(true, "faceID", "lockout"));
            Assert.IsTrue(availability.Available);
            Assert.AreEqual(BiometryType.FaceID, availability.BiometryType);
            Assert.IsNull(availability.Reason);
        }

        [Test]
        public void UnknownStringsFallBackToSafeValues()
        {
            var availability = BiometricsMapping.NormalizeAvailability(new NativeAvailability(false, "retina", "aliens"));
            Assert.IsFalse(availability.Available);
            Assert.AreEqual(BiometryType.None, availability.BiometryType);
            Assert.AreEqual(AvailabilityReason.Unknown, availability.Reason);
        }

        [Test]
        public void MissingAvailabilityIsUnavailable()
        {
            var availability = BiometricsMapping.NormalizeAvailability(null);
            Assert.IsFalse(availability.Available);
            Assert.AreEqual(AvailabilityReason.Unknown, availability.Reason);
        }

        [TestCase("faceID", BiometryType.FaceID)]
        [TestCase("touchID", BiometryType.TouchID)]
        [TestCase("opticID", BiometryType.OpticID)]
        [TestCase("fingerprint", BiometryType.Fingerprint)]
        [TestCase("face", BiometryType.Face)]
        [TestCase("iris", BiometryType.Iris)]
        [TestCase("multiple", BiometryType.Multiple)]
        [TestCase("none", BiometryType.None)]
        [TestCase(null, BiometryType.None)]
        public void BiometryTypesMap(string raw, BiometryType expected)
        {
            Assert.AreEqual(expected, BiometricsMapping.ParseBiometryType(raw));
        }

        [TestCase("notEnrolled", AvailabilityReason.NotEnrolled)]
        [TestCase("noHardware", AvailabilityReason.NoHardware)]
        [TestCase("lockout", AvailabilityReason.Lockout)]
        [TestCase("weakOnly", AvailabilityReason.WeakOnly)]
        [TestCase("unknown", AvailabilityReason.Unknown)]
        public void AvailabilityReasonsMap(string raw, AvailabilityReason expected)
        {
            Assert.AreEqual(expected, BiometricsMapping.ParseAvailabilityReason(raw));
        }

        [TestCase("cancelled", BiometricFailureReason.Cancelled)]
        [TestCase("fallback", BiometricFailureReason.Fallback)]
        [TestCase("failed", BiometricFailureReason.Failed)]
        [TestCase("lockout", BiometricFailureReason.Lockout)]
        [TestCase("unavailable", BiometricFailureReason.Unavailable)]
        [TestCase("unsupported", BiometricFailureReason.Unsupported)]
        [TestCase("timeout", BiometricFailureReason.Timeout)]
        [TestCase("busy", BiometricFailureReason.Busy)]
        [TestCase("invalidated", BiometricFailureReason.Error)]
        [TestCase("keyMissing", BiometricFailureReason.Error)]
        [TestCase("error", BiometricFailureReason.Error)]
        [TestCase("somethingNew", BiometricFailureReason.Error)]
        [TestCase(null, BiometricFailureReason.Error)]
        public void FailureReasonsMap(string raw, BiometricFailureReason expected)
        {
            var result = BiometricsMapping.NormalizeResult(new NativeResult(false, raw, null));
            Assert.IsFalse(result.Success);
            Assert.AreEqual(expected, result.Reason);
        }

        [TestCase("valid", EnrollmentKeyStatus.Valid)]
        [TestCase("missing", EnrollmentKeyStatus.Missing)]
        [TestCase("invalidated", EnrollmentKeyStatus.Invalidated)]
        [TestCase("unavailable", EnrollmentKeyStatus.Unavailable)]
        [TestCase(null, EnrollmentKeyStatus.Unavailable)]
        public void KeyStatusesMap(string raw, EnrollmentKeyStatus expected)
        {
            Assert.AreEqual(expected, BiometricsMapping.ParseKeyStatus(raw));
        }

        [Test]
        public void SuccessIgnoresReasonAndMessage()
        {
            var result = BiometricsMapping.NormalizeResult(new NativeResult(true, "error", "ignored"));
            Assert.IsTrue(result.Success);
            Assert.IsNull(result.Reason);
            Assert.IsNull(result.Message);
        }

        [Test]
        public void EmptyMessageBecomesNull()
        {
            var result = BiometricsMapping.NormalizeResult(new NativeResult(false, "cancelled", ""));
            Assert.IsNull(result.Message);
        }

        [Test]
        public void MalformedResultIsAnError()
        {
            var result = BiometricsMapping.NormalizeResult(null);
            Assert.AreEqual(BiometricFailureReason.Error, result.Reason);
            Assert.AreEqual("Malformed native result", result.Message);
        }

        [TestCase(0, 60000)]
        [TestCase(-5, 60000)]
        [TestCase(1500, 1500)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void TimeoutsResolve(int value, int expected)
        {
            Assert.AreEqual(expected, BiometricsMapping.ResolveTimeout(value, BiometricsMapping.DefaultPromptTimeoutMs));
        }

        [TestCase("com.example.app.parentShortcut", true)]
        [TestCase("", false)]
        [TestCase("   ", false)]
        [TestCase(" padded", false)]
        [TestCase("a/b", false)]
        [TestCase("a\\b", false)]
        [TestCase("a b", false)]
        [TestCase("a\n", false)]
        [TestCase("caf\u00e9", false)]
        [TestCase("a-b_c.D9", true)]
        [TestCase(null, false)]
        public void KeyNamesValidate(string keyName, bool valid)
        {
            Assert.AreEqual(valid, BiometricsMapping.ValidateKeyName(keyName) == null);
        }

        [Test]
        public void OverlongKeyNameIsRejected()
        {
            Assert.IsNotNull(BiometricsMapping.ValidateKeyName(new string('k', BiometricsMapping.MaxKeyNameLength + 1)));
            Assert.IsNull(BiometricsMapping.ValidateKeyName(new string('k', BiometricsMapping.MaxKeyNameLength)));
        }

        [Test]
        public void OptionsNeedATitle()
        {
            Assert.IsNotNull(BiometricsMapping.ValidateOptions(null, false));
            Assert.IsNotNull(BiometricsMapping.ValidateOptions(new AuthenticateOptions { Title = " " }, false));
            Assert.IsNull(BiometricsMapping.ValidateOptions(new AuthenticateOptions { Title = "Confirm" }, false));
        }

        [Test]
        public void KeyBoundPromptsRequireStrongBiometricsOnly()
        {
            var weak = new AuthenticateOptions { Title = "Confirm", Strength = BiometricStrength.Weak };
            var credential = new AuthenticateOptions { Title = "Confirm", AllowDeviceCredential = true };
            Assert.IsNull(BiometricsMapping.ValidateOptions(weak, false));
            Assert.IsNull(BiometricsMapping.ValidateOptions(credential, false));
            Assert.IsNotNull(BiometricsMapping.ValidateOptions(weak, true));
            Assert.IsNotNull(BiometricsMapping.ValidateOptions(credential, true));
        }

        [Test]
        public void NativePromptCarriesEveryOption()
        {
            var options = new AuthenticateOptions
            {
                Title = "T",
                Subtitle = "S",
                FallbackLabel = "F",
                CancelLabel = "C",
                Strength = BiometricStrength.Weak,
                AllowDeviceCredential = true
            };
            var prompt = BiometricsMapping.ToNative(options, 1234, "key");
            Assert.AreEqual("T", prompt.Title);
            Assert.AreEqual("S", prompt.Subtitle);
            Assert.AreEqual("F", prompt.FallbackLabel);
            Assert.AreEqual("C", prompt.CancelLabel);
            Assert.AreEqual(1234, prompt.TimeoutMs);
            Assert.IsFalse(prompt.Strong);
            Assert.IsTrue(prompt.AllowDeviceCredential);
            Assert.AreEqual("key", prompt.EnrollmentKey);
        }

        [Test]
        public void NullOptionStringsBecomeEmpty()
        {
            var prompt = BiometricsMapping.ToNative(new AuthenticateOptions { Title = "T", Subtitle = null, FallbackLabel = null }, 10, null);
            Assert.AreEqual("", prompt.Subtitle);
            Assert.AreEqual("", prompt.FallbackLabel);
            Assert.AreEqual("", prompt.EnrollmentKey);
        }
    }
}
