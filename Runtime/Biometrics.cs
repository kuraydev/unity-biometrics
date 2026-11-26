using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Kuraydev.Biometrics
{
    public static class Biometrics
    {
        static readonly object sync = new object();
        static BiometricsClient client;
        static SynchronizationContext mainContext;

        public static BiometricsClient Default
        {
            get
            {
                lock (sync)
                {
                    if (client == null) client = new BiometricsClient(CreatePlatformNative(), MainContext());
                    return client;
                }
            }
        }

        public static void SetNative(IBiometricsNative native)
        {
            lock (sync)
            {
                client = new BiometricsClient(native, MainContext());
            }
        }

        public static Task<Availability> GetAvailabilityAsync(BiometricStrength strength = BiometricStrength.Strong)
        {
            return Default.GetAvailabilityAsync(strength);
        }

        public static Task<BiometricResult> AuthenticateAsync(AuthenticateOptions options)
        {
            return Default.AuthenticateAsync(options);
        }

        public static Task<BiometricResult> CreateEnrollmentKeyAsync(string keyName, AuthenticateOptions options)
        {
            return Default.CreateEnrollmentKeyAsync(keyName, options);
        }

        public static Task<bool> IsEnrollmentKeyValidAsync(string keyName)
        {
            return Default.IsEnrollmentKeyValidAsync(keyName);
        }

        public static Task<EnrollmentKeyStatus> GetEnrollmentKeyStatusAsync(string keyName)
        {
            return Default.GetEnrollmentKeyStatusAsync(keyName);
        }

        public static Task DeleteEnrollmentKeyAsync(string keyName)
        {
            return Default.DeleteEnrollmentKeyAsync(keyName);
        }

        public static void Cancel()
        {
            Default.Cancel();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            lock (sync)
            {
                client = null;
                mainContext = SynchronizationContext.Current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CaptureMainContext()
        {
            lock (sync)
            {
                if (mainContext == null) mainContext = SynchronizationContext.Current;
            }
        }

        static SynchronizationContext MainContext()
        {
            if (mainContext == null) mainContext = SynchronizationContext.Current;
            return mainContext;
        }

        static IBiometricsNative CreatePlatformNative()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return new IosBiometricsNative();
#elif UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidBiometricsNative();
#else
            return new StubBiometricsNative();
#endif
        }
    }
}
