using System;

namespace UnityBiometrics
{
    public enum BiometryType
    {
        None,
        FaceID,
        TouchID,
        OpticID,
        Fingerprint,
        Face,
        Iris,
        Multiple
    }

    public enum AvailabilityReason
    {
        NotEnrolled,
        NoHardware,
        Lockout,
        WeakOnly,
        Unknown
    }

    public enum BiometricStrength
    {
        Strong,
        Weak
    }

    public enum BiometricFailureReason
    {
        Cancelled,
        Fallback,
        Failed,
        Lockout,
        Unavailable,
        Unsupported,
        Timeout,
        Busy,
        Error
    }

    public enum EnrollmentKeyStatus
    {
        Valid,
        Missing,
        Invalidated,
        Unavailable
    }

    public sealed class Availability
    {
        public Availability(bool available, BiometryType biometryType, AvailabilityReason? reason)
        {
            Available = available;
            BiometryType = biometryType;
            Reason = available ? null : reason ?? AvailabilityReason.Unknown;
        }

        public bool Available { get; }
        public BiometryType BiometryType { get; }
        public AvailabilityReason? Reason { get; }

        public override string ToString()
        {
            return Available
                ? $"Availability(available, {BiometryType})"
                : $"Availability(unavailable, {BiometryType}, {Reason})";
        }
    }

    public sealed class BiometricResult
    {
        public static readonly BiometricResult Succeeded = new BiometricResult(true, null, null);

        BiometricResult(bool success, BiometricFailureReason? reason, string message)
        {
            Success = success;
            Reason = reason;
            Message = message;
        }

        public bool Success { get; }
        public BiometricFailureReason? Reason { get; }
        public string Message { get; }

        public static BiometricResult Failed(BiometricFailureReason reason, string message = null)
        {
            return new BiometricResult(false, reason, string.IsNullOrEmpty(message) ? null : message);
        }

        public override string ToString()
        {
            if (Success) return "BiometricResult(success)";
            return Message == null ? $"BiometricResult({Reason})" : $"BiometricResult({Reason}: {Message})";
        }
    }

    [Serializable]
    public sealed class AuthenticateOptions
    {
        public string Title = "";
        public string Subtitle = "";
        public string FallbackLabel = "";
        public string CancelLabel = "";
        public int TimeoutMs;
        public BiometricStrength Strength = BiometricStrength.Strong;
        public bool AllowDeviceCredential;
        public string EnrollmentKey = "";
    }
}
