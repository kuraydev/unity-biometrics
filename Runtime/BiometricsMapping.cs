namespace Kuraydev.Biometrics
{
    internal static class BiometricsMapping
    {
        public const int DefaultPromptTimeoutMs = 60000;
        public const int DefaultQueryTimeoutMs = 5000;
        public const int MaxKeyNameLength = 128;

        public static int ResolveTimeout(int value, int fallback)
        {
            return value > 0 ? value : fallback;
        }

        public static BiometryType ParseBiometryType(string value)
        {
            switch (value)
            {
                case "faceID": return BiometryType.FaceID;
                case "touchID": return BiometryType.TouchID;
                case "opticID": return BiometryType.OpticID;
                case "fingerprint": return BiometryType.Fingerprint;
                case "face": return BiometryType.Face;
                case "iris": return BiometryType.Iris;
                case "multiple": return BiometryType.Multiple;
                default: return BiometryType.None;
            }
        }

        public static AvailabilityReason ParseAvailabilityReason(string value)
        {
            switch (value)
            {
                case "notEnrolled": return AvailabilityReason.NotEnrolled;
                case "noHardware": return AvailabilityReason.NoHardware;
                case "lockout": return AvailabilityReason.Lockout;
                case "weakOnly": return AvailabilityReason.WeakOnly;
                default: return AvailabilityReason.Unknown;
            }
        }

        public static BiometricFailureReason ParseFailureReason(string value)
        {
            switch (value)
            {
                case "cancelled": return BiometricFailureReason.Cancelled;
                case "fallback": return BiometricFailureReason.Fallback;
                case "lockout": return BiometricFailureReason.Lockout;
                case "invalidated": return BiometricFailureReason.Invalidated;
                case "unavailable": return BiometricFailureReason.Unavailable;
                case "keyMissing": return BiometricFailureReason.KeyMissing;
                default: return BiometricFailureReason.Error;
            }
        }

        public static EnrollmentKeyStatus ParseKeyStatus(string value)
        {
            switch (value)
            {
                case "valid": return EnrollmentKeyStatus.Valid;
                case "missing": return EnrollmentKeyStatus.Missing;
                case "invalidated": return EnrollmentKeyStatus.Invalidated;
                default: return EnrollmentKeyStatus.Unavailable;
            }
        }

        public static Availability Unavailable(AvailabilityReason reason)
        {
            return new Availability(false, BiometryType.None, reason);
        }

        public static Availability NormalizeAvailability(NativeAvailability raw)
        {
            if (raw == null) return Unavailable(AvailabilityReason.Unknown);
            var type = ParseBiometryType(raw.BiometryType);
            if (raw.Available) return new Availability(true, type, null);
            return new Availability(false, type, ParseAvailabilityReason(raw.Reason));
        }

        public static BiometricResult NormalizeResult(NativeResult raw)
        {
            if (raw == null) return BiometricResult.Failed(BiometricFailureReason.Error, "Malformed native result");
            if (raw.Success) return BiometricResult.Succeeded;
            return BiometricResult.Failed(ParseFailureReason(raw.Reason), raw.Message);
        }

        public static string ValidateKeyName(string keyName)
        {
            if (string.IsNullOrWhiteSpace(keyName)) return "Key name must be a non-empty string";
            if (keyName.Trim() != keyName) return "Key name must not start or end with whitespace";
            if (keyName.Length > MaxKeyNameLength) return $"Key name must be at most {MaxKeyNameLength} characters";
            if (keyName.IndexOf('/') >= 0 || keyName.IndexOf('\\') >= 0) return "Key name must not contain path separators";
            return null;
        }

        public static string ValidateOptions(AuthenticateOptions options, bool keyBound)
        {
            if (options == null) return "Authenticate options are required";
            if (string.IsNullOrWhiteSpace(options.Title)) return "Title must be a non-empty string";
            if (keyBound && (options.Strength != BiometricStrength.Strong || options.AllowDeviceCredential))
            {
                return "Enrollment keys require strong biometrics without device credential";
            }
            return null;
        }

        public static NativePrompt ToNative(AuthenticateOptions options, int timeoutMs, string enrollmentKey)
        {
            return new NativePrompt(
                options.Title,
                options.Subtitle,
                options.FallbackLabel,
                options.CancelLabel,
                timeoutMs,
                options.Strength == BiometricStrength.Strong,
                options.AllowDeviceCredential,
                enrollmentKey);
        }
    }
}
