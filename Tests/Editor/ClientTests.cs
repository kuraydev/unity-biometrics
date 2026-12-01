using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityBiometrics.Tests
{
    public class ClientTests
    {
        const string Key = "com.example.tests.key";

        static readonly AuthenticateOptions Prompt = new AuthenticateOptions
        {
            Title = "Confirm",
            FallbackLabel = "Use something else"
        };

        sealed class ThrowingNative : IBiometricsNative
        {
            public void GetAvailability(bool strong, Action<NativeAvailability> done) => throw new InvalidOperationException("boom");
            public void Authenticate(NativePrompt prompt, Action<NativeResult> done) => throw new InvalidOperationException("boom");
            public void CreateEnrollmentKey(string keyName, NativePrompt prompt, Action<NativeResult> done) => throw new InvalidOperationException("boom");
            public void GetEnrollmentKeyStatus(string keyName, Action<string> done) => throw new InvalidOperationException("boom");
            public void DeleteEnrollmentKey(string keyName, Action done) => throw new InvalidOperationException("boom");
            public void Cancel() => throw new InvalidOperationException("boom");
        }

        sealed class SilentNative : IBiometricsNative
        {
            public void GetAvailability(bool strong, Action<NativeAvailability> done) { }
            public void Authenticate(NativePrompt prompt, Action<NativeResult> done) { }
            public void CreateEnrollmentKey(string keyName, NativePrompt prompt, Action<NativeResult> done) { }
            public void GetEnrollmentKeyStatus(string keyName, Action<string> done) { }
            public void DeleteEnrollmentKey(string keyName, Action done) { }
            public void Cancel() { }
        }

        sealed class QueueContext : SynchronizationContext
        {
            readonly BlockingCollection<Action> queue = new BlockingCollection<Action>();

            public override void Post(SendOrPostCallback callback, object state)
            {
                queue.Add(() => callback(state));
            }

            public bool RunOne(TimeSpan wait)
            {
                if (!queue.TryTake(out var work, wait)) return false;
                work();
                return true;
            }
        }

        static T Await<T>(Task<T> task)
        {
            Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(10)), "task did not finish");
            return task.Result;
        }

        static void Await(Task task)
        {
            Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(10)), "task did not finish");
        }

        static void WaitUntil(Func<bool> condition)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.Less(watch.ElapsedMilliseconds, 10000, "condition never became true");
                Thread.Sleep(5);
            }
        }

        [Test]
        public void AvailabilityComesFromTheBackend()
        {
            var stub = new StubBiometricsNative { Availability = new NativeAvailability(false, "fingerprint", "weakOnly") };
            var availability = Await(new BiometricsClient(stub).GetAvailabilityAsync());
            Assert.IsFalse(availability.Available);
            Assert.AreEqual(BiometryType.Fingerprint, availability.BiometryType);
            Assert.AreEqual(AvailabilityReason.WeakOnly, availability.Reason);
        }

        [Test]
        public void AuthenticateReturnsTheBackendResult()
        {
            var stub = new StubBiometricsNative { NextResult = new NativeResult(false, "fallback", "tapped") };
            var result = Await(new BiometricsClient(stub).AuthenticateAsync(Prompt));
            Assert.AreEqual(BiometricFailureReason.Fallback, result.Reason);
            Assert.AreEqual("tapped", result.Message);
        }

        [Test]
        public void AuthenticateForwardsStrengthAndCredentialChoice()
        {
            var stub = new StubBiometricsNative();
            var options = new AuthenticateOptions { Title = "Confirm", Strength = BiometricStrength.Weak, AllowDeviceCredential = true, TimeoutMs = 900 };
            Assert.IsTrue(Await(new BiometricsClient(stub).AuthenticateAsync(options)).Success);
            Assert.IsFalse(stub.LastPrompt.Strong);
            Assert.IsTrue(stub.LastPrompt.AllowDeviceCredential);
            Assert.AreEqual(900, stub.LastPrompt.TimeoutMs);
        }

        [Test]
        public void DefaultsAreStrongWithoutCredential()
        {
            var stub = new StubBiometricsNative();
            Await(new BiometricsClient(stub).AuthenticateAsync(new AuthenticateOptions { Title = "Confirm" }));
            Assert.IsTrue(stub.LastPrompt.Strong);
            Assert.IsFalse(stub.LastPrompt.AllowDeviceCredential);
            Assert.AreEqual(BiometricsMapping.DefaultPromptTimeoutMs, stub.LastPrompt.TimeoutMs);
        }

        [Test]
        public void InvalidOptionsNeverReachTheBackend()
        {
            var stub = new StubBiometricsNative();
            var result = Await(new BiometricsClient(stub).AuthenticateAsync(new AuthenticateOptions { Title = "" }));
            Assert.AreEqual(BiometricFailureReason.Error, result.Reason);
            Assert.IsNull(stub.LastPrompt);
        }

        [Test]
        public void MissingBackendIsUnavailable()
        {
            var client = new BiometricsClient(null);
            Assert.AreEqual(BiometricFailureReason.Unavailable, Await(client.AuthenticateAsync(Prompt)).Reason);
            Assert.IsFalse(Await(client.GetAvailabilityAsync()).Available);
            Assert.AreEqual(EnrollmentKeyStatus.Unavailable, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            Await(client.DeleteEnrollmentKeyAsync(Key));
            client.Cancel();
        }

        [Test]
        public void ThrowingBackendNeverThrows()
        {
            var client = new BiometricsClient(new ThrowingNative());
            var result = Await(client.AuthenticateAsync(Prompt));
            Assert.AreEqual(BiometricFailureReason.Error, result.Reason);
            Assert.AreEqual("boom", result.Message);
            Assert.AreEqual(AvailabilityReason.Unknown, Await(client.GetAvailabilityAsync()).Reason);
            Assert.AreEqual(EnrollmentKeyStatus.Unavailable, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            Await(client.DeleteEnrollmentKeyAsync(Key));
            Assert.DoesNotThrow(() => client.Cancel());
        }

        [Test]
        public void QueriesThatNeverAnswerTimeOut()
        {
            var client = new BiometricsClient(new SilentNative(), null, 50);
            Assert.AreEqual(AvailabilityReason.Unknown, Await(client.GetAvailabilityAsync()).Reason);
            Assert.AreEqual(EnrollmentKeyStatus.Unavailable, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            Await(client.DeleteEnrollmentKeyAsync(Key));
        }

        [Test]
        public void SecondPromptWhileOneIsOpenIsBusy()
        {
            var stub = new StubBiometricsNative { NeverAnswers = true };
            var client = new BiometricsClient(stub);
            var first = client.AuthenticateAsync(Prompt);
            var second = Await(client.AuthenticateAsync(Prompt));
            Assert.AreEqual(BiometricFailureReason.Busy, second.Reason);
            StringAssert.Contains("already in progress", second.Message);
            stub.CompletePending(new NativeResult(true, null, null));
            Assert.IsTrue(Await(first).Success);
        }

        [Test]
        public void PromptThatNeverAnswersTimesOutAndCancels()
        {
            var stub = new StubBiometricsNative { NeverAnswers = true };
            var client = new BiometricsClient(stub);
            var result = Await(client.AuthenticateAsync(new AuthenticateOptions { Title = "Confirm", TimeoutMs = 50 }));
            Assert.AreEqual(BiometricFailureReason.Timeout, result.Reason);
            Assert.AreEqual("Biometric prompt timed out after 50ms", result.Message);
            Assert.AreEqual(1, stub.CancelCount);
        }

        [Test]
        public void PromptCanRunAgainAfterATimeout()
        {
            var stub = new StubBiometricsNative { NeverAnswers = true };
            var client = new BiometricsClient(stub);
            Await(client.AuthenticateAsync(new AuthenticateOptions { Title = "Confirm", TimeoutMs = 30 }));
            stub.NeverAnswers = false;
            stub.CompletePending(new NativeResult(false, "cancelled", null));
            Assert.IsTrue(Await(client.AuthenticateAsync(Prompt)).Success);
        }

        [Test]
        public void LateSuccessAfterACreateTimeoutIsRolledBack()
        {
            var stub = new StubBiometricsNative { NeverAnswers = true };
            var client = new BiometricsClient(stub);
            var result = Await(client.CreateEnrollmentKeyAsync(Key, new AuthenticateOptions { Title = "Confirm", TimeoutMs = 30 }));
            Assert.AreEqual(BiometricFailureReason.Timeout, result.Reason);
            stub.CompletePending(new NativeResult(true, null, null));
            WaitUntil(() => stub.PeekKeyStatus(Key) == EnrollmentKeyStatus.Missing);
        }

        [Test]
        public void CancelResolvesTheOpenPromptAsCancelled()
        {
            var stub = new StubBiometricsNative { NeverAnswers = true };
            var client = new BiometricsClient(stub);
            var pending = client.AuthenticateAsync(Prompt);
            stub.NeverAnswers = false;
            client.Cancel();
            Assert.AreEqual(BiometricFailureReason.Cancelled, Await(pending).Reason);
        }

        [Test]
        public void EnrollmentKeyLifecycle()
        {
            var stub = new StubBiometricsNative();
            var client = new BiometricsClient(stub);
            Assert.AreEqual(EnrollmentKeyStatus.Missing, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            Assert.IsTrue(Await(client.CreateEnrollmentKeyAsync(Key, Prompt)).Success);
            Assert.AreEqual(EnrollmentKeyStatus.Valid, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            var bound = new AuthenticateOptions { Title = "Confirm", EnrollmentKey = Key };
            Assert.IsTrue(Await(client.AuthenticateAsync(bound)).Success);
            Assert.AreEqual(Key, stub.LastPrompt.EnrollmentKey);
            Await(client.DeleteEnrollmentKeyAsync(Key));
            Assert.AreEqual(EnrollmentKeyStatus.Missing, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            var missing = Await(client.AuthenticateAsync(bound));
            Assert.AreEqual(BiometricFailureReason.Error, missing.Reason);
            StringAssert.Contains("No enrollment key", missing.Message);
        }

        [Test]
        public void FailedCreateLeavesNoKey()
        {
            var stub = new StubBiometricsNative { NextResult = new NativeResult(false, "cancelled", null) };
            var client = new BiometricsClient(stub);
            Assert.AreEqual(BiometricFailureReason.Cancelled, Await(client.CreateEnrollmentKeyAsync(Key, Prompt)).Reason);
            Assert.AreEqual(EnrollmentKeyStatus.Missing, Await(client.GetEnrollmentKeyStatusAsync(Key)));
        }

        [Test]
        public void InvalidatedKeyReportsOnceAndIsCleared()
        {
            var stub = new StubBiometricsNative();
            stub.SetKeyStatus(Key, EnrollmentKeyStatus.Invalidated);
            var client = new BiometricsClient(stub);
            Assert.AreEqual(EnrollmentKeyStatus.Invalidated, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            Assert.AreEqual(EnrollmentKeyStatus.Missing, Await(client.GetEnrollmentKeyStatusAsync(Key)));
        }

        [Test]
        public void KeyBoundAuthenticateReportsInvalidation()
        {
            var stub = new StubBiometricsNative();
            stub.SetKeyStatus(Key, EnrollmentKeyStatus.Invalidated);
            var client = new BiometricsClient(stub);
            var result = Await(client.AuthenticateAsync(new AuthenticateOptions { Title = "Confirm", EnrollmentKey = Key }));
            Assert.AreEqual(BiometricFailureReason.Error, result.Reason);
            StringAssert.Contains("invalidated by a biometric enrollment change", result.Message);
        }

        [Test]
        public void KeyBoundAuthenticateStillReportsInvalidationAfterStatusCheck()
        {
            var stub = new StubBiometricsNative();
            var client = new BiometricsClient(stub);
            Await(client.CreateEnrollmentKeyAsync(Key, Prompt));
            stub.SetKeyStatus(Key, EnrollmentKeyStatus.Invalidated);
            Assert.AreEqual(EnrollmentKeyStatus.Invalidated, Await(client.GetEnrollmentKeyStatusAsync(Key)));
            var options = new AuthenticateOptions { Title = "Confirm", EnrollmentKey = Key };
            var result = Await(client.AuthenticateAsync(options));
            Assert.AreEqual(BiometricFailureReason.Error, result.Reason);
            StringAssert.Contains("invalidated by a biometric enrollment change", result.Message);
            Assert.AreEqual(result.Message, Await(client.AuthenticateAsync(options)).Message);
            Assert.IsTrue(Await(client.CreateEnrollmentKeyAsync(Key, Prompt)).Success);
            Assert.IsTrue(Await(client.AuthenticateAsync(options)).Success);
            stub.SetKeyStatus(Key, EnrollmentKeyStatus.Invalidated);
            Await(client.GetEnrollmentKeyStatusAsync(Key));
            Await(client.DeleteEnrollmentKeyAsync(Key));
            StringAssert.Contains("No enrollment key", Await(client.AuthenticateAsync(options)).Message);
        }

        [Test]
        public void KeyBoundAuthenticateRejectsWeakOrCredentialOptions()
        {
            var stub = new StubBiometricsNative();
            var client = new BiometricsClient(stub);
            var weak = new AuthenticateOptions { Title = "Confirm", EnrollmentKey = Key, Strength = BiometricStrength.Weak };
            Assert.AreEqual(BiometricFailureReason.Error, Await(client.AuthenticateAsync(weak)).Reason);
            Assert.IsNull(stub.LastPrompt);
        }

        [Test]
        public void CreateIgnoresStrengthAndCredentialOptions()
        {
            var stub = new StubBiometricsNative();
            var client = new BiometricsClient(stub);
            var options = new AuthenticateOptions { Title = "Confirm", Strength = BiometricStrength.Weak, AllowDeviceCredential = true };
            Assert.IsTrue(Await(client.CreateEnrollmentKeyAsync(Key, options)).Success);
            Assert.IsTrue(stub.LastPrompt.Strong);
            Assert.IsFalse(stub.LastPrompt.AllowDeviceCredential);
            Assert.AreEqual(EnrollmentKeyStatus.Valid, Await(client.GetEnrollmentKeyStatusAsync(Key)));
        }

        [Test]
        public void IsEnrollmentKeyValidIsTrueOnlyForAValidKey()
        {
            var stub = new StubBiometricsNative();
            var client = new BiometricsClient(stub);
            Assert.IsFalse(Await(client.IsEnrollmentKeyValidAsync(Key)));
            Await(client.CreateEnrollmentKeyAsync(Key, Prompt));
            Assert.IsTrue(Await(client.IsEnrollmentKeyValidAsync(Key)));
            stub.SetKeyStatus(Key, EnrollmentKeyStatus.Invalidated);
            Assert.IsFalse(Await(client.IsEnrollmentKeyValidAsync(Key)));
            Assert.IsFalse(Await(new BiometricsClient(null).IsEnrollmentKeyValidAsync(Key)));
            Assert.IsFalse(Await(client.IsEnrollmentKeyValidAsync("a/b")));
        }

        [Test]
        public void InvalidKeyNamesAreRejected()
        {
            var stub = new StubBiometricsNative();
            var client = new BiometricsClient(stub);
            Assert.AreEqual(BiometricFailureReason.Error, Await(client.CreateEnrollmentKeyAsync("", Prompt)).Reason);
            Assert.AreEqual(BiometricFailureReason.Error, Await(client.CreateEnrollmentKeyAsync("a b", Prompt)).Reason);
            Assert.AreEqual(BiometricFailureReason.Error, Await(client.AuthenticateAsync(new AuthenticateOptions { Title = "Confirm", EnrollmentKey = "a/b" })).Reason);
            Assert.AreEqual(EnrollmentKeyStatus.Unavailable, Await(client.GetEnrollmentKeyStatusAsync("a/b")));
        }

        [Test]
        public void ResultsAreDeliveredThroughTheMainContext()
        {
            var context = new QueueContext();
            var stub = new StubBiometricsNative { NeverAnswers = true };
            var client = new BiometricsClient(stub, context);
            var pending = client.AuthenticateAsync(Prompt);
            stub.CompletePending(new NativeResult(true, null, null));
            Thread.Sleep(50);
            Assert.IsFalse(pending.IsCompleted);
            Assert.IsTrue(context.RunOne(TimeSpan.FromSeconds(10)));
            Assert.IsTrue(Await(pending).Success);
        }

        [Test]
        public void ImmediateResultsOnTheMainContextSkipTheQueue()
        {
            var context = new QueueContext();
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                var client = new BiometricsClient(new StubBiometricsNative(), context);
                var availability = client.GetAvailabilityAsync();
                Assert.IsTrue(availability.IsCompleted);
                Assert.IsTrue(availability.Result.Available);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }
    }
}
