namespace UnityBiometrics
{
    internal static class BiometricsMapping
    {
        public const int DefaultPromptTimeoutMs = 60000;
        public const int DefaultQueryTimeoutMs = 5000;
        public const int MaxKeyNameLength = 128;
        public const string KeyNameMessage = "Key name must be 1-128 characters of A-Z, a-z, 0-9, '.', '_' or '-'";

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
                case "failed": return BiometricFailureReason.Failed;
                case "lockout": return BiometricFailureReason.Lockout;
                case "unavailable": return BiometricFailureReason.Unavailable;
                case "unsupported": return BiometricFailureReason.Unsupported;
                case "timeout": return BiometricFailureReason.Timeout;
                case "busy": return BiometricFailureReason.Busy;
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
            return IsValidKeyName(keyName) ? null : KeyNameMessage;
        }

        public static bool IsValidKeyName(string keyName)
        {
            if (keyName == null || keyName.Length == 0 || keyName.Length > MaxKeyNameLength) return false;
            foreach (var c in keyName)
            {
                var allowed = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-';
                if (!allowed) return false;
            }
            return true;
        }

        public static string ValidateOptions(AuthenticateOptions options, bool keyBound)
        {
            if (options == null) return "Authenticate options are required";
            if (string.IsNullOrWhiteSpace(options.Title)) return "Title must be a non-empty string";
            if (keyBound && (options.Strength != BiometricStrength.Strong || options.AllowDeviceCredential))
            {
                return "Enrollment-bound authentication requires strong biometrics without device credential";
            }
            return null;
        }

        public static AuthenticateOptions ForCreate(AuthenticateOptions options)
        {
            return new AuthenticateOptions
            {
                Title = options.Title,
                Subtitle = options.Subtitle,
                FallbackLabel = options.FallbackLabel,
                CancelLabel = options.CancelLabel,
                TimeoutMs = options.TimeoutMs
            };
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
