using System;
using System.Collections.Generic;

namespace UnityBiometrics
{
    public sealed class StubBiometricsNative : IBiometricsNative
    {
        readonly object sync = new object();
        readonly Dictionary<string, EnrollmentKeyStatus> keys = new Dictionary<string, EnrollmentKeyStatus>();
        readonly HashSet<string> invalidatedKeys = new HashSet<string>();
        public const string InvalidatedMessage = "The enrollment key was invalidated by a biometric enrollment change";
        Action<NativeResult> pending;
        string pendingKey;

        public NativeAvailability Availability { get; set; } = new NativeAvailability(true, "faceID", null);
        public NativeResult NextResult { get; set; } = new NativeResult(true, null, null);
        public bool NeverAnswers { get; set; }
        public NativePrompt LastPrompt { get; private set; }
        public int CancelCount { get; private set; }

        public void SetKeyStatus(string keyName, EnrollmentKeyStatus status)
        {
            lock (sync)
            {
                invalidatedKeys.Remove(keyName);
                if (status == EnrollmentKeyStatus.Missing) keys.Remove(keyName);
                else keys[keyName] = status;
            }
        }

        public EnrollmentKeyStatus PeekKeyStatus(string keyName)
        {
            lock (sync)
            {
                return keys.TryGetValue(keyName, out var status) ? status : EnrollmentKeyStatus.Missing;
            }
        }

        public void CompletePending(NativeResult result)
        {
            Action<NativeResult> done;
            string key;
            lock (sync)
            {
                done = pending;
                key = pendingKey;
                pending = null;
                pendingKey = null;
                if (done != null && key != null && result != null && result.Success) {
                    keys[key] = EnrollmentKeyStatus.Valid;
                    invalidatedKeys.Remove(key);
                }
            }
            done?.Invoke(result);
        }

        public void GetAvailability(bool strong, Action<NativeAvailability> done)
        {
            done(Availability);
        }

        public void Authenticate(NativePrompt prompt, Action<NativeResult> done)
        {
            LastPrompt = prompt;
            if (prompt.EnrollmentKey.Length > 0)
            {
                lock (sync)
                {
                    if (!keys.TryGetValue(prompt.EnrollmentKey, out var status))
                    {
                        if (invalidatedKeys.Contains(prompt.EnrollmentKey))
                            done(new NativeResult(false, "invalidated", InvalidatedMessage));
                        else
                            done(new NativeResult(false, "keyMissing", "No enrollment key with this name"));
                        return;
                    }
                    if (status == EnrollmentKeyStatus.Invalidated)
                    {
                        keys.Remove(prompt.EnrollmentKey);
                        invalidatedKeys.Add(prompt.EnrollmentKey);
                        done(new NativeResult(false, "invalidated", InvalidatedMessage));
                        return;
                    }
                }
            }
            Answer(null, done);
        }

        public void CreateEnrollmentKey(string keyName, NativePrompt prompt, Action<NativeResult> done)
        {
            LastPrompt = prompt;
            Answer(keyName, done);
        }

        public void GetEnrollmentKeyStatus(string keyName, Action<string> done)
        {
            string status;
            lock (sync)
            {
                if (!keys.TryGetValue(keyName, out var current)) status = "missing";
                else if (current == EnrollmentKeyStatus.Invalidated)
                {
                    keys.Remove(keyName);
                    invalidatedKeys.Add(keyName);
                    status = "invalidated";
                }
                else if (current == EnrollmentKeyStatus.Unavailable) status = "unavailable";
                else status = "valid";
            }
            done(status);
        }

        public void DeleteEnrollmentKey(string keyName, Action done)
        {
            bool cancelPending;
            lock (sync)
            {
                keys.Remove(keyName);
                invalidatedKeys.Remove(keyName);
                cancelPending = pendingKey == keyName;
            }
            if (cancelPending) CompletePending(new NativeResult(false, "cancelled", "Deleted"));
            done();
        }

        public void Cancel()
        {
            CancelCount++;
            Action<NativeResult> done;
            lock (sync)
            {
                done = NeverAnswers ? null : pending;
                if (done != null)
                {
                    pending = null;
                    pendingKey = null;
                }
            }
            done?.Invoke(new NativeResult(false, "cancelled", "Cancelled by the app"));
        }

        void Answer(string keyName, Action<NativeResult> done)
        {
            lock (sync)
            {
                if (pending != null)
                {
                    done(new NativeResult(false, "busy", "Another biometric prompt is already in progress"));
                    return;
                }
                if (NeverAnswers)
                {
                    pending = done;
                    pendingKey = keyName;
                    return;
                }
                if (keyName != null && NextResult != null && NextResult.Success) keys[keyName] = EnrollmentKeyStatus.Valid;
                if (keyName != null && NextResult != null && NextResult.Success) invalidatedKeys.Remove(keyName);
            }
            done(NextResult);
        }
    }
}
