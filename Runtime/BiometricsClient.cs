using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kuraydev.Biometrics
{
    public sealed class BiometricsClient
    {
        struct Outcome<T>
        {
            public bool Completed;
            public T Value;
        }

        readonly SynchronizationContext mainContext;
        readonly int queryTimeoutMs;
        int promptInFlight;

        public BiometricsClient(IBiometricsNative native, SynchronizationContext mainContext = null, int queryTimeoutMs = 0)
        {
            Native = native;
            this.mainContext = mainContext;
            this.queryTimeoutMs = BiometricsMapping.ResolveTimeout(queryTimeoutMs, BiometricsMapping.DefaultQueryTimeoutMs);
        }

        public IBiometricsNative Native { get; }

        public Task<Availability> GetAvailabilityAsync(BiometricStrength strength = BiometricStrength.Strong)
        {
            var fallback = BiometricsMapping.Unavailable(AvailabilityReason.Unknown);
            return Deliver(QueryAvailability(strength), fallback);
        }

        public Task<BiometricResult> AuthenticateAsync(AuthenticateOptions options)
        {
            return Deliver(RunPrompt(false, null, options), UnexpectedFailure());
        }

        public Task<BiometricResult> CreateEnrollmentKeyAsync(string keyName, AuthenticateOptions options)
        {
            return Deliver(RunPrompt(true, keyName, options), UnexpectedFailure());
        }

        public async Task<bool> IsEnrollmentKeyValidAsync(string keyName)
        {
            return await GetEnrollmentKeyStatusAsync(keyName).ConfigureAwait(false) == EnrollmentKeyStatus.Valid;
        }

        public Task<EnrollmentKeyStatus> GetEnrollmentKeyStatusAsync(string keyName)
        {
            return Deliver(QueryKeyStatus(keyName), EnrollmentKeyStatus.Unavailable);
        }

        public Task DeleteEnrollmentKeyAsync(string keyName)
        {
            return Deliver(DeleteKey(keyName), false);
        }

        public void Cancel()
        {
            if (Native == null) return;
            try
            {
                Native.Cancel();
            }
            catch (Exception)
            {
            }
        }

        static BiometricResult UnexpectedFailure()
        {
            return BiometricResult.Failed(BiometricFailureReason.Error, "Unexpected failure");
        }

        async Task<Availability> QueryAvailability(BiometricStrength strength)
        {
            if (Native == null) return BiometricsMapping.Unavailable(AvailabilityReason.Unknown);
            var strong = strength == BiometricStrength.Strong;
            var raw = await Query<NativeAvailability>(done => Native.GetAvailability(strong, done), null).ConfigureAwait(false);
            return BiometricsMapping.NormalizeAvailability(raw);
        }

        async Task<EnrollmentKeyStatus> QueryKeyStatus(string keyName)
        {
            if (Native == null) return EnrollmentKeyStatus.Unavailable;
            if (BiometricsMapping.ValidateKeyName(keyName) != null) return EnrollmentKeyStatus.Unavailable;
            var raw = await Query<string>(done => Native.GetEnrollmentKeyStatus(keyName, done), null).ConfigureAwait(false);
            return BiometricsMapping.ParseKeyStatus(raw);
        }

        async Task<bool> DeleteKey(string keyName)
        {
            if (Native == null) return false;
            if (BiometricsMapping.ValidateKeyName(keyName) != null) return false;
            return await Query<bool>(done => Native.DeleteEnrollmentKey(keyName, () => done(true)), false).ConfigureAwait(false);
        }

        async Task<T> Query<T>(Action<Action<T>> start, T fallback)
        {
            var source = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                start(value => source.TrySetResult(value));
            }
            catch (Exception)
            {
                return fallback;
            }
            var outcome = await WithTimeout(source.Task, queryTimeoutMs).ConfigureAwait(false);
            return outcome.Completed ? outcome.Value : fallback;
        }

        async Task<BiometricResult> RunPrompt(bool creating, string keyName, AuthenticateOptions options)
        {
            if (Native == null)
            {
                return BiometricResult.Failed(BiometricFailureReason.Unavailable, "No native biometrics backend");
            }
            if (creating && options != null) options = BiometricsMapping.ForCreate(options);
            var boundKey = creating ? keyName : options?.EnrollmentKey;
            var keyBound = creating || !string.IsNullOrEmpty(boundKey);
            var invalid = keyBound ? BiometricsMapping.ValidateKeyName(boundKey) : null;
            if (invalid == null) invalid = BiometricsMapping.ValidateOptions(options, keyBound);
            if (invalid != null) return BiometricResult.Failed(BiometricFailureReason.Error, invalid);
            if (Interlocked.CompareExchange(ref promptInFlight, 1, 0) != 0)
            {
                return BiometricResult.Failed(BiometricFailureReason.Busy, "Another biometric prompt is already in progress");
            }
            try
            {
                var timeoutMs = BiometricsMapping.ResolveTimeout(options.TimeoutMs, BiometricsMapping.DefaultPromptTimeoutMs);
                var prompt = BiometricsMapping.ToNative(options, timeoutMs, creating ? "" : boundKey ?? "");
                var source = new TaskCompletionSource<NativeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                try
                {
                    if (creating) Native.CreateEnrollmentKey(keyName, prompt, result => source.TrySetResult(result));
                    else Native.Authenticate(prompt, result => source.TrySetResult(result));
                }
                catch (Exception error)
                {
                    return BiometricResult.Failed(BiometricFailureReason.Error, error.Message);
                }
                var outcome = await WithTimeout(source.Task, timeoutMs).ConfigureAwait(false);
                if (!outcome.Completed)
                {
                    Cancel();
                    if (creating) RollBackLateSuccess(source.Task, keyName);
                    return BiometricResult.Failed(BiometricFailureReason.Timeout, $"Biometric prompt timed out after {timeoutMs}ms");
                }
                return BiometricsMapping.NormalizeResult(outcome.Value);
            }
            finally
            {
                Interlocked.Exchange(ref promptInFlight, 0);
            }
        }

        void RollBackLateSuccess(Task<NativeResult> late, string keyName)
        {
            late.ContinueWith(task =>
            {
                if (task.Status != TaskStatus.RanToCompletion) return;
                if (!BiometricsMapping.NormalizeResult(task.Result).Success) return;
                try
                {
                    Native.DeleteEnrollmentKey(keyName, () => { });
                }
                catch (Exception)
                {
                }
            }, TaskScheduler.Default);
        }

        static async Task<Outcome<T>> WithTimeout<T>(Task<T> task, int timeoutMs)
        {
            if (!task.IsCompleted)
            {
                using (var cancellation = new CancellationTokenSource())
                {
                    var winner = await Task.WhenAny(task, Task.Delay(timeoutMs, cancellation.Token)).ConfigureAwait(false);
                    if (winner != task) return default(Outcome<T>);
                    cancellation.Cancel();
                }
            }
            return new Outcome<T> { Completed = true, Value = await task.ConfigureAwait(false) };
        }

        Task<T> Deliver<T>(Task<T> work, T fallback)
        {
            var context = mainContext;
            if (work.IsCompleted && (context == null || SynchronizationContext.Current == context))
            {
                return Task.FromResult(work.Status == TaskStatus.RanToCompletion ? work.Result : fallback);
            }
            var delivered = new TaskCompletionSource<T>();
            work.ContinueWith(task =>
            {
                var value = task.Status == TaskStatus.RanToCompletion ? task.Result : fallback;
                if (context == null) delivered.TrySetResult(value);
                else context.Post(_ => delivered.TrySetResult(value), null);
            }, TaskScheduler.Default);
            return delivered.Task;
        }
    }
}
