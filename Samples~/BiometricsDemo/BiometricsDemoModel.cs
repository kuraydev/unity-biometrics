using System;
using System.Collections.Generic;
using System.Globalization;
using UnityBiometrics;

namespace UnityBiometrics.Demo
{
    public enum DemoTone
    {
        Ok,
        Bad,
        Warn,
        Neutral
    }

    public enum DemoRing
    {
        Idle,
        Busy,
        Ok,
        Bad,
        Warn,
        Neutral
    }

    public struct DemoSpan
    {
        public DemoSpan(string text, DemoTone? tone)
        {
            Text = text;
            Tone = tone;
        }

        public string Text { get; }
        public DemoTone? Tone { get; }
    }

    public sealed class DemoEntry
    {
        DemoEntry(string operation, string time, bool? success, BiometricFailureReason? reason, string message, string value, DemoTone tone, double seconds)
        {
            Operation = operation;
            Time = time;
            Success = success;
            Reason = reason;
            Message = message;
            Value = value;
            Tone = tone;
            Seconds = seconds;
        }

        public string Operation { get; }
        public string Time { get; }
        public bool? Success { get; }
        public BiometricFailureReason? Reason { get; }
        public string Message { get; }
        public string Value { get; }
        public DemoTone Tone { get; }
        public double Seconds { get; }

        public bool IsAuthentication => Operation.StartsWith(BiometricsDemoModel.Authenticate, StringComparison.Ordinal);

        public static DemoEntry FromResult(string operation, string time, BiometricResult result, double seconds)
        {
            if (result.Success) return new DemoEntry(operation, time, true, null, null, null, DemoTone.Ok, seconds);
            var reason = result.Reason ?? BiometricFailureReason.Error;
            return new DemoEntry(operation, time, false, reason, result.Message, null, DemoText.FailureTone(reason), seconds);
        }

        public static DemoEntry Info(string operation, string time, string value, DemoTone tone)
        {
            return new DemoEntry(operation, time, null, null, null, value, tone, 0);
        }

        public string Glyph
        {
            get
            {
                if (Success == true) return "check";
                if (Success == null) return Tone == DemoTone.Bad ? "x" : "info";
                if (Tone == DemoTone.Neutral) return "dash";
                if (Tone == DemoTone.Warn) return "clock";
                return "x";
            }
        }

        public IReadOnlyList<DemoSpan> ResultSpans()
        {
            if (Success == true)
            {
                return new[] { new DemoSpan("Success", DemoTone.Ok), new DemoSpan(" · " + DemoText.Seconds(Seconds), DemoTone.Neutral) };
            }
            if (Success == null) return new[] { new DemoSpan(Value, Tone) };
            var reason = Reason ?? BiometricFailureReason.Error;
            return new[] { new DemoSpan(reason.ToString(), Tone), new DemoSpan(" · " + DemoText.FailureText(reason), DemoTone.Neutral) };
        }
    }

    public sealed class DemoHero
    {
        public DemoHero(DemoRing ring, string glyph, string title, string subtitle)
        {
            Ring = ring;
            Glyph = glyph;
            Title = title;
            Subtitle = subtitle;
        }

        public DemoRing Ring { get; }
        public string Glyph { get; }
        public string Title { get; }
        public string Subtitle { get; }
    }

    public static class DemoText
    {
        public static string TypeName(BiometryType type)
        {
            switch (type)
            {
                case BiometryType.FaceID: return "Face ID";
                case BiometryType.TouchID: return "Touch ID";
                case BiometryType.OpticID: return "Optic ID";
                case BiometryType.Fingerprint: return "Fingerprint";
                case BiometryType.Face: return "Face unlock";
                case BiometryType.Iris: return "Iris";
                default: return "Biometrics";
            }
        }

        public static string FailureText(BiometricFailureReason reason)
        {
            switch (reason)
            {
                case BiometricFailureReason.Cancelled: return "Prompt cancelled";
                case BiometricFailureReason.Fallback: return "User chose fallback";
                case BiometricFailureReason.Failed: return "Not recognised";
                case BiometricFailureReason.Lockout: return "Biometrics locked out";
                case BiometricFailureReason.Unavailable: return "Biometrics unavailable";
                case BiometricFailureReason.Unsupported: return "Not supported here";
                case BiometricFailureReason.Timeout: return "Prompt timed out";
                case BiometricFailureReason.Busy: return "Another prompt is in flight";
                default: return "Platform error";
            }
        }

        public static DemoTone FailureTone(BiometricFailureReason reason)
        {
            switch (reason)
            {
                case BiometricFailureReason.Cancelled:
                case BiometricFailureReason.Fallback:
                    return DemoTone.Neutral;
                case BiometricFailureReason.Busy:
                case BiometricFailureReason.Timeout:
                    return DemoTone.Warn;
                default:
                    return DemoTone.Bad;
            }
        }

        public static DemoTone KeyTone(EnrollmentKeyStatus status)
        {
            switch (status)
            {
                case EnrollmentKeyStatus.Valid: return DemoTone.Ok;
                case EnrollmentKeyStatus.Invalidated: return DemoTone.Warn;
                case EnrollmentKeyStatus.Unavailable: return DemoTone.Bad;
                default: return DemoTone.Neutral;
            }
        }

        public static string ReasonText(AvailabilityReason reason, BiometryType type)
        {
            switch (reason)
            {
                case AvailabilityReason.NotEnrolled:
                    return type == BiometryType.FaceID
                        ? "No face is set up. Add one in Settings › Face ID & Passcode."
                        : type == BiometryType.TouchID
                            ? "No fingerprint is set up. Add one in Settings › Touch ID & Passcode."
                            : "Nothing is enrolled. Add a fingerprint or face in Settings.";
                case AvailabilityReason.NoHardware: return "This device has no biometric sensor.";
                case AvailabilityReason.Lockout: return "Too many failed attempts. Unlock the device with the passcode first.";
                case AvailabilityReason.WeakOnly: return "Only Class 2 biometrics. Turn on \"Weak\" to allow them.";
                default: return "The platform did not say why.";
            }
        }

        public static string Seconds(double seconds)
        {
            return seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
        }
    }

    public sealed class BiometricsDemoModel
    {
        public const string DefaultKeyName = "com.example.biometricsdemo";
        public const string Authenticate = "Authenticate";
        public const string AuthenticateWithKey = "Authenticate with key";
        public const string CreateKey = "Create key";
        public const string KeyStatus = "Key status";
        public const string DeleteKey = "Delete key";
        public const string CheckAvailability = "Availability";

        readonly List<DemoEntry> log = new List<DemoEntry>();

        public BiometricsDemoModel(string keyName, bool android)
        {
            KeyName = keyName;
            Android = android;
        }

        public string KeyName { get; }
        public bool Android { get; }
        public Availability Availability { get; set; }
        public EnrollmentKeyStatus? Key { get; set; }
        public bool Weak { get; set; }
        public bool Passcode { get; set; }
        public string Busy { get; set; }
        public IReadOnlyList<DemoEntry> Log => log;
        public DemoEntry Latest => log.Count > 0 ? log[0] : null;

        public bool IsBusy => Busy != null;
        public bool PromptOnScreen => Busy == Authenticate || Busy == AuthenticateWithKey || Busy == CreateKey;

        public BiometryType Type => Availability?.BiometryType ?? BiometryType.None;
        public string TypeName => DemoText.TypeName(Type);

        public bool ShowsFingerprint
        {
            get
            {
                var type = Type;
                if (type == BiometryType.Fingerprint || type == BiometryType.TouchID) return true;
                return Android && (type == BiometryType.None || type == BiometryType.Multiple);
            }
        }

        public string BioGlyph => ShowsFingerprint ? "fingerprint" : "faceid";

        public BiometricStrength Strength => Weak ? BiometricStrength.Weak : BiometricStrength.Strong;

        public void Add(DemoEntry entry)
        {
            log.Insert(0, entry);
        }

        public void Clear()
        {
            log.Clear();
        }

        public DemoEntry LatestAuthentication()
        {
            var latest = Latest;
            return latest != null && latest.IsAuthentication ? latest : null;
        }

        public DemoHero Hero()
        {
            if (PromptOnScreen)
            {
                var title = Busy == CreateKey ? "Creating key…" : "Waiting for " + TypeName + "…";
                return new DemoHero(DemoRing.Busy, BioGlyph + "-thin", title, "The system prompt is on screen.");
            }
            var auth = LatestAuthentication();
            var unavailable = Availability != null && !Availability.Available;
            if (auth == null && unavailable)
            {
                var reason = Availability.Reason ?? AvailabilityReason.Unknown;
                return new DemoHero(DemoRing.Neutral, BioGlyph + "-thin", TypeName + " not set up", DemoText.ReasonText(reason, Type));
            }
            if (auth != null)
            {
                if (auth.Success == true)
                {
                    return new DemoHero(DemoRing.Ok, "check", "Authenticated", DemoText.Seconds(auth.Seconds) + " · tap to run again");
                }
                var reason = auth.Reason ?? BiometricFailureReason.Error;
                var subtitle = auth.Message ?? DemoText.FailureText(reason);
                if (unavailable) subtitle += " · " + DemoText.ReasonText(Availability.Reason ?? AvailabilityReason.Unknown, Type);
                return new DemoHero(RingFor(auth.Tone), auth.Glyph, reason.ToString(), subtitle);
            }
            var strength = Weak ? "Weak or strong" : "Strong";
            return new DemoHero(DemoRing.Idle, BioGlyph + "-thin", "Tap to authenticate", strength + " biometrics · passcode " + (Passcode ? "allowed" : "off"));
        }

        public static DemoRing RingFor(DemoTone tone)
        {
            switch (tone)
            {
                case DemoTone.Ok: return DemoRing.Ok;
                case DemoTone.Warn: return DemoRing.Warn;
                case DemoTone.Neutral: return DemoRing.Neutral;
                default: return DemoRing.Bad;
            }
        }

        public AuthenticateOptions PromptOptions(AuthenticateOptions template, bool withKey)
        {
            return new AuthenticateOptions
            {
                Title = template.Title,
                Subtitle = template.Subtitle,
                FallbackLabel = template.FallbackLabel,
                CancelLabel = template.CancelLabel,
                TimeoutMs = template.TimeoutMs,
                Strength = withKey ? BiometricStrength.Strong : Strength,
                AllowDeviceCredential = !withKey && Passcode,
                EnrollmentKey = withKey ? KeyName : ""
            };
        }

        public AuthenticateOptions KeyOptions(AuthenticateOptions template)
        {
            return new AuthenticateOptions
            {
                Title = template.Title,
                Subtitle = template.Subtitle,
                FallbackLabel = template.FallbackLabel,
                CancelLabel = template.CancelLabel,
                TimeoutMs = template.TimeoutMs
            };
        }

        public static DemoEntry AvailabilityEntry(string time, Availability availability)
        {
            var value = availability.Available
                ? "Available, " + availability.BiometryType
                : "Unavailable, " + (availability.Reason ?? AvailabilityReason.Unknown);
            return DemoEntry.Info(CheckAvailability, time, value, availability.Available ? DemoTone.Ok : DemoTone.Bad);
        }

        public static DemoEntry DeletedEntry(string time)
        {
            return DemoEntry.Info(DeleteKey, time, "Deleted", DemoTone.Neutral);
        }

        public static DemoEntry KeyStatusEntry(string time, EnrollmentKeyStatus status)
        {
            return DemoEntry.Info(KeyStatus, time, status.ToString(), DemoText.KeyTone(status));
        }
    }
}
