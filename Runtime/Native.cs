using System;

namespace Kuraydev.Biometrics
{
    public sealed class NativeAvailability
    {
        public NativeAvailability(bool available, string biometryType, string reason)
        {
            Available = available;
            BiometryType = biometryType;
            Reason = reason;
        }

        public bool Available { get; }
        public string BiometryType { get; }
        public string Reason { get; }
    }

    public sealed class NativeResult
    {
        public NativeResult(bool success, string reason, string message)
        {
            Success = success;
            Reason = reason;
            Message = message;
        }

        public bool Success { get; }
        public string Reason { get; }
        public string Message { get; }
    }

    public sealed class NativePrompt
    {
        public NativePrompt(
            string title,
            string subtitle,
            string fallbackLabel,
            string cancelLabel,
            int timeoutMs,
            bool strong,
            bool allowDeviceCredential,
            string enrollmentKey)
        {
            Title = title ?? "";
            Subtitle = subtitle ?? "";
            FallbackLabel = fallbackLabel ?? "";
            CancelLabel = cancelLabel ?? "";
            TimeoutMs = timeoutMs;
            Strong = strong;
            AllowDeviceCredential = allowDeviceCredential;
            EnrollmentKey = enrollmentKey ?? "";
        }

        public string Title { get; }
        public string Subtitle { get; }
        public string FallbackLabel { get; }
        public string CancelLabel { get; }
        public int TimeoutMs { get; }
        public bool Strong { get; }
        public bool AllowDeviceCredential { get; }
        public string EnrollmentKey { get; }
    }

    public interface IBiometricsNative
    {
        void GetAvailability(bool strong, Action<NativeAvailability> done);
        void Authenticate(NativePrompt prompt, Action<NativeResult> done);
        void CreateEnrollmentKey(string keyName, NativePrompt prompt, Action<NativeResult> done);
        void GetEnrollmentKeyStatus(string keyName, Action<string> done);
        void DeleteEnrollmentKey(string keyName, Action done);
        void Cancel();
    }
}
