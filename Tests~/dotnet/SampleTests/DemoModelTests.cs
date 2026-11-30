using System.Linq;
using UnityBiometrics.Demo;
using NUnit.Framework;

namespace UnityBiometrics.Tests
{
    public class DemoModelTests
    {
        static BiometricsDemoModel Model(bool android = false)
        {
            return new BiometricsDemoModel(BiometricsDemoModel.DefaultKeyName, android)
            {
                Availability = new Availability(true, BiometryType.FaceID, null)
            };
        }

        static DemoEntry Auth(BiometricResult result, double seconds = 1.2)
        {
            return DemoEntry.FromResult(BiometricsDemoModel.Authenticate, "14:02:11", result, seconds);
        }

        [Test]
        public void RestingHeroInvitesATapAndNamesTheOptions()
        {
            var model = Model();
            var hero = model.Hero();
            Assert.AreEqual(DemoRing.Idle, hero.Ring);
            Assert.AreEqual("faceid-thin", hero.Glyph);
            Assert.AreEqual("Tap to authenticate", hero.Title);
            Assert.AreEqual("Strong biometrics · passcode off", hero.Subtitle);

            model.Weak = true;
            model.Passcode = true;
            Assert.AreEqual("Weak or strong biometrics · passcode allowed", model.Hero().Subtitle);
        }

        [TestCase(BiometricsDemoModel.Authenticate, "Waiting for Face ID…")]
        [TestCase(BiometricsDemoModel.AuthenticateWithKey, "Waiting for Face ID…")]
        [TestCase(BiometricsDemoModel.CreateKey, "Creating key…")]
        public void PromptsInFlightShowTheBusyRing(string operation, string title)
        {
            var model = Model();
            model.Busy = operation;
            var hero = model.Hero();
            Assert.IsTrue(model.PromptOnScreen);
            Assert.AreEqual(DemoRing.Busy, hero.Ring);
            Assert.AreEqual(title, hero.Title);
            Assert.AreEqual("The system prompt is on screen.", hero.Subtitle);
        }

        [Test]
        public void QuickQueriesDisableControlsWithoutTheBusyRing()
        {
            var model = Model();
            model.Busy = BiometricsDemoModel.KeyStatus;
            Assert.IsTrue(model.IsBusy);
            Assert.IsFalse(model.PromptOnScreen);
            Assert.AreEqual(DemoRing.Idle, model.Hero().Ring);
        }

        [Test]
        public void SuccessShowsTheDurationAndACheck()
        {
            var model = Model();
            model.Add(Auth(BiometricResult.Succeeded, 1.23));
            var hero = model.Hero();
            Assert.AreEqual(DemoRing.Ok, hero.Ring);
            Assert.AreEqual("check", hero.Glyph);
            Assert.AreEqual("Authenticated", hero.Title);
            Assert.AreEqual("1.2 s · tap to run again", hero.Subtitle);
        }

        [Test]
        public void FailurePrefersThePlatformMessage()
        {
            var model = Model();
            model.Add(Auth(BiometricResult.Failed(BiometricFailureReason.Lockout, "Biometry is locked out.")));
            var hero = model.Hero();
            Assert.AreEqual(DemoRing.Bad, hero.Ring);
            Assert.AreEqual("x", hero.Glyph);
            Assert.AreEqual("Lockout", hero.Title);
            Assert.AreEqual("Biometry is locked out.", hero.Subtitle);
        }

        [TestCase(BiometricFailureReason.Cancelled, DemoRing.Neutral, "dash")]
        [TestCase(BiometricFailureReason.Fallback, DemoRing.Neutral, "dash")]
        [TestCase(BiometricFailureReason.Timeout, DemoRing.Warn, "clock")]
        [TestCase(BiometricFailureReason.Busy, DemoRing.Warn, "clock")]
        [TestCase(BiometricFailureReason.Failed, DemoRing.Bad, "x")]
        [TestCase(BiometricFailureReason.Unavailable, DemoRing.Bad, "x")]
        [TestCase(BiometricFailureReason.Error, DemoRing.Bad, "x")]
        public void FailureReasonsPickToneAndGlyph(BiometricFailureReason reason, DemoRing ring, string glyph)
        {
            var model = Model();
            model.Add(Auth(BiometricResult.Failed(reason)));
            var hero = model.Hero();
            Assert.AreEqual(ring, hero.Ring);
            Assert.AreEqual(glyph, hero.Glyph);
            Assert.AreEqual(DemoText.FailureText(reason), hero.Subtitle);
        }

        [Test]
        public void UnavailableWithoutAnAttemptExplainsWhy()
        {
            var model = Model();
            model.Availability = new Availability(false, BiometryType.FaceID, AvailabilityReason.NotEnrolled);
            var hero = model.Hero();
            Assert.AreEqual(DemoRing.Neutral, hero.Ring);
            Assert.AreEqual("Face ID not set up", hero.Title);
            Assert.AreEqual("No face is set up. Add one in Settings › Face ID & Passcode.", hero.Subtitle);
        }

        [Test]
        public void UnavailableAttemptAppendsTheReason()
        {
            var model = Model();
            model.Availability = new Availability(false, BiometryType.FaceID, AvailabilityReason.NotEnrolled);
            model.Add(Auth(BiometricResult.Failed(BiometricFailureReason.Unavailable)));
            var hero = model.Hero();
            Assert.AreEqual("Unavailable", hero.Title);
            Assert.AreEqual("Biometrics unavailable · No face is set up. Add one in Settings › Face ID & Passcode.", hero.Subtitle);
        }

        [Test]
        public void OnlyTheLatestEntryDrivesTheRing()
        {
            var model = Model();
            model.Add(Auth(BiometricResult.Succeeded));
            model.Add(BiometricsDemoModel.KeyStatusEntry("14:03:00", EnrollmentKeyStatus.Valid));
            Assert.IsNull(model.LatestAuthentication());
            Assert.AreEqual(DemoRing.Idle, model.Hero().Ring);
        }

        [Test]
        public void ResultSpansMatchTheHistoryRows()
        {
            var success = Auth(BiometricResult.Succeeded, 0.94).ResultSpans();
            Assert.AreEqual("Success · 0.9 s", string.Concat(success.Select(span => span.Text)));
            Assert.AreEqual(DemoTone.Ok, success[0].Tone);

            var failure = Auth(BiometricResult.Failed(BiometricFailureReason.Timeout, "ignored here")).ResultSpans();
            Assert.AreEqual("Timeout · Prompt timed out", string.Concat(failure.Select(span => span.Text)));
            Assert.AreEqual(DemoTone.Warn, failure[0].Tone);

            var availability = BiometricsDemoModel.AvailabilityEntry("14:04:47", new Availability(false, BiometryType.FaceID, AvailabilityReason.NotEnrolled));
            Assert.AreEqual("Unavailable, NotEnrolled", availability.ResultSpans().Single().Text);
            Assert.AreEqual(DemoTone.Bad, availability.Tone);
            Assert.AreEqual("x", availability.Glyph);

            var deleted = BiometricsDemoModel.DeletedEntry("14:05:00");
            Assert.AreEqual(DemoTone.Neutral, deleted.Tone);
            Assert.AreEqual("info", deleted.Glyph);
        }

        [Test]
        public void NewestEntryComesFirstAndClearEmptiesTheLog()
        {
            var model = Model();
            model.Add(Auth(BiometricResult.Succeeded));
            model.Add(BiometricsDemoModel.DeletedEntry("14:05:00"));
            Assert.AreEqual(2, model.Log.Count);
            Assert.AreEqual(BiometricsDemoModel.DeleteKey, model.Latest.Operation);
            model.Clear();
            Assert.IsNull(model.Latest);
        }

        [Test]
        public void KeyPromptsAreStrongAndNeverFallBackToThePasscode()
        {
            var model = Model();
            model.Weak = true;
            model.Passcode = true;
            var template = new AuthenticateOptions { Title = "Confirm", TimeoutMs = 5000 };

            var plain = model.PromptOptions(template, false);
            Assert.AreEqual(BiometricStrength.Weak, plain.Strength);
            Assert.IsTrue(plain.AllowDeviceCredential);
            Assert.AreEqual("", plain.EnrollmentKey);

            var keyed = model.PromptOptions(template, true);
            Assert.AreEqual(BiometricStrength.Strong, keyed.Strength);
            Assert.IsFalse(keyed.AllowDeviceCredential);
            Assert.AreEqual(BiometricsDemoModel.DefaultKeyName, keyed.EnrollmentKey);
            Assert.AreEqual("Confirm", keyed.Title);
            Assert.AreEqual(5000, keyed.TimeoutMs);
        }

        [Test]
        public void GlyphFollowsTheSensor()
        {
            Assert.AreEqual("faceid", Model().BioGlyph);
            var android = Model(true);
            android.Availability = new Availability(false, BiometryType.None, AvailabilityReason.NoHardware);
            Assert.AreEqual("fingerprint", android.BioGlyph);
            var touch = Model();
            touch.Availability = new Availability(true, BiometryType.TouchID, null);
            Assert.AreEqual("fingerprint", touch.BioGlyph);
            Assert.AreEqual("Touch ID", touch.TypeName);
        }
    }
}
