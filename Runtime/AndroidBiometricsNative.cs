#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;

namespace UnityBiometrics
{
    internal sealed class AndroidBiometricsNative : IBiometricsNative
    {
        const string BridgeClass = "com.unitybiometrics.Biometrics";
        const string CallbackInterface = "com.unitybiometrics.BiometricsCallback";

        sealed class Callback : AndroidJavaProxy
        {
            readonly Action<NativeAvailability> availability;
            readonly Action<NativeResult> result;
            readonly Action<string> status;

            public Callback(Action<NativeAvailability> availability, Action<NativeResult> result, Action<string> status)
                : base(CallbackInterface)
            {
                this.availability = availability;
                this.result = result;
                this.status = status;
            }

            void onAvailability(bool available, string biometryType, string reason)
            {
                availability?.Invoke(new NativeAvailability(available, biometryType, reason));
            }

            void onResult(bool success, string reason, string message)
            {
                result?.Invoke(new NativeResult(success, reason, message));
            }

            void onStatus(string value)
            {
                status?.Invoke(value);
            }
        }

        static void Call(string method, params object[] args)
        {
            AndroidJNI.AttachCurrentThread();
            using (var bridge = new AndroidJavaClass(BridgeClass))
            {
                bridge.CallStatic(method, args);
            }
        }

        public void GetAvailability(bool strong, Action<NativeAvailability> done)
        {
            Call("getAvailability", strong, new Callback(done, null, null));
        }

        public void Authenticate(NativePrompt prompt, Action<NativeResult> done)
        {
            Call(
                "authenticate",
                prompt.Title,
                prompt.Subtitle,
                prompt.FallbackLabel,
                prompt.CancelLabel,
                prompt.TimeoutMs,
                prompt.Strong,
                prompt.AllowDeviceCredential,
                prompt.EnrollmentKey,
                new Callback(null, done, null));
        }

        public void CreateEnrollmentKey(string keyName, NativePrompt prompt, Action<NativeResult> done)
        {
            Call(
                "createEnrollmentKey",
                keyName,
                prompt.Title,
                prompt.Subtitle,
                prompt.FallbackLabel,
                prompt.CancelLabel,
                prompt.TimeoutMs,
                new Callback(null, done, null));
        }

        public void GetEnrollmentKeyStatus(string keyName, Action<string> done)
        {
            Call("getEnrollmentKeyStatus", keyName, new Callback(null, null, done));
        }

        public void DeleteEnrollmentKey(string keyName, Action done)
        {
            Call("deleteEnrollmentKey", keyName, new Callback(null, null, _ => done()));
        }

        public void Cancel()
        {
            Call("cancel");
        }
    }
}
#endif
