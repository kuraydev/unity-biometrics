#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AOT;

namespace Kuraydev.Biometrics
{
    internal sealed class IosBiometricsNative : IBiometricsNative
    {
        delegate void AvailabilityCallback(int requestId, int available, string biometryType, string reason);
        delegate void ResultCallback(int requestId, int success, string reason, string message);
        delegate void StatusCallback(int requestId, string status);

        [DllImport("__Internal")]
        static extern void KDBiometrics_GetAvailability(int requestId, AvailabilityCallback callback);

        [DllImport("__Internal")]
        static extern void KDBiometrics_Authenticate(
            int requestId,
            string title,
            string subtitle,
            string fallbackLabel,
            string cancelLabel,
            int allowDeviceCredential,
            string enrollmentKey,
            ResultCallback callback);

        [DllImport("__Internal")]
        static extern void KDBiometrics_CreateEnrollmentKey(
            int requestId,
            string keyName,
            string title,
            string subtitle,
            string fallbackLabel,
            string cancelLabel,
            ResultCallback callback);

        [DllImport("__Internal")]
        static extern void KDBiometrics_GetEnrollmentKeyStatus(int requestId, string keyName, StatusCallback callback);

        [DllImport("__Internal")]
        static extern void KDBiometrics_DeleteEnrollmentKey(int requestId, string keyName, StatusCallback callback);

        [DllImport("__Internal")]
        static extern void KDBiometrics_Cancel();

        static readonly AvailabilityCallback OnAvailabilityDelegate = OnAvailability;
        static readonly ResultCallback OnResultDelegate = OnResult;
        static readonly StatusCallback OnStatusDelegate = OnStatus;
        static readonly object Sync = new object();
        static readonly Dictionary<int, Delegate> Pending = new Dictionary<int, Delegate>();
        static int nextId;

        public void GetAvailability(bool strong, Action<NativeAvailability> done)
        {
            KDBiometrics_GetAvailability(Register(done), OnAvailabilityDelegate);
        }

        public void Authenticate(NativePrompt prompt, Action<NativeResult> done)
        {
            KDBiometrics_Authenticate(
                Register(done),
                prompt.Title,
                prompt.Subtitle,
                prompt.FallbackLabel,
                prompt.CancelLabel,
                prompt.AllowDeviceCredential ? 1 : 0,
                prompt.EnrollmentKey,
                OnResultDelegate);
        }

        public void CreateEnrollmentKey(string keyName, NativePrompt prompt, Action<NativeResult> done)
        {
            KDBiometrics_CreateEnrollmentKey(
                Register(done),
                keyName,
                prompt.Title,
                prompt.Subtitle,
                prompt.FallbackLabel,
                prompt.CancelLabel,
                OnResultDelegate);
        }

        public void GetEnrollmentKeyStatus(string keyName, Action<string> done)
        {
            KDBiometrics_GetEnrollmentKeyStatus(Register(done), keyName, OnStatusDelegate);
        }

        public void DeleteEnrollmentKey(string keyName, Action done)
        {
            Action<string> finished = _ => done();
            KDBiometrics_DeleteEnrollmentKey(Register(finished), keyName, OnStatusDelegate);
        }

        public void Cancel()
        {
            KDBiometrics_Cancel();
        }

        static int Register(Delegate done)
        {
            lock (Sync)
            {
                nextId = nextId == int.MaxValue ? 1 : nextId + 1;
                Pending[nextId] = done;
                return nextId;
            }
        }

        static T Take<T>(int requestId) where T : class
        {
            lock (Sync)
            {
                if (!Pending.TryGetValue(requestId, out var done)) return null;
                Pending.Remove(requestId);
                return done as T;
            }
        }

        [MonoPInvokeCallback(typeof(AvailabilityCallback))]
        static void OnAvailability(int requestId, int available, string biometryType, string reason)
        {
            Take<Action<NativeAvailability>>(requestId)?.Invoke(new NativeAvailability(available != 0, biometryType, reason));
        }

        [MonoPInvokeCallback(typeof(ResultCallback))]
        static void OnResult(int requestId, int success, string reason, string message)
        {
            Take<Action<NativeResult>>(requestId)?.Invoke(new NativeResult(success != 0, reason, message));
        }

        [MonoPInvokeCallback(typeof(StatusCallback))]
        static void OnStatus(int requestId, string status)
        {
            Take<Action<string>>(requestId)?.Invoke(status);
        }
    }
}
#endif
