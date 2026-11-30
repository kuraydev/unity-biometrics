package com.unitybiometrics;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import androidx.biometric.BiometricManager;
import androidx.biometric.BiometricPrompt;

import org.junit.Test;

public class PromptErrorsTest {

  private static final int STRONG = BiometricManager.Authenticators.BIOMETRIC_STRONG;
  private static final int WEAK = BiometricManager.Authenticators.BIOMETRIC_WEAK;
  private static final int CREDENTIAL = BiometricManager.Authenticators.DEVICE_CREDENTIAL;

  @Test
  public void promptErrorsMapToReasons() {
    assertEquals("fallback", PromptErrors.reasonFor(BiometricPrompt.ERROR_NEGATIVE_BUTTON, true));
    assertEquals("cancelled", PromptErrors.reasonFor(BiometricPrompt.ERROR_USER_CANCELED, true));
    assertEquals("cancelled", PromptErrors.reasonFor(BiometricPrompt.ERROR_CANCELED, true));
    assertEquals("cancelled", PromptErrors.reasonFor(BiometricPrompt.ERROR_TIMEOUT, true));
    assertEquals("lockout", PromptErrors.reasonFor(BiometricPrompt.ERROR_LOCKOUT, true));
    assertEquals("lockout", PromptErrors.reasonFor(BiometricPrompt.ERROR_LOCKOUT_PERMANENT, true));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_NO_BIOMETRICS, true));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_HW_NOT_PRESENT, true));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_HW_UNAVAILABLE, true));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_NO_DEVICE_CREDENTIAL, true));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_SECURITY_UPDATE_REQUIRED, true));
    assertEquals("error", PromptErrors.reasonFor(BiometricPrompt.ERROR_VENDOR, true));
    assertEquals("error", PromptErrors.reasonFor(BiometricPrompt.ERROR_UNABLE_TO_PROCESS, true));
    assertEquals("error", PromptErrors.reasonFor(-42, true));
  }

  @Test
  public void negativeButtonFollowsTheLabelsGiven() {
    assertEquals("cancelled", PromptErrors.reasonFor(BiometricPrompt.ERROR_NEGATIVE_BUTTON, false));
    assertTrue(PromptErrors.negativeIsFallback("Use password"));
    assertFalse(PromptErrors.negativeIsFallback(" "));
    assertFalse(PromptErrors.negativeIsFallback(null));
    assertEquals("Use password", PromptErrors.negativeLabel("Stop", "Use password"));
    assertEquals("Stop", PromptErrors.negativeLabel("Stop", ""));
    assertEquals("Cancel", PromptErrors.negativeLabel(null, null));
  }

  @Test
  public void strongWithCredentialIsUnsupportedOnAndroid9And10() {
    assertEquals(PromptErrors.UNSUPPORTED, PromptErrors.authenticators(28, true, true));
    assertEquals(PromptErrors.UNSUPPORTED, PromptErrors.authenticators(29, true, true));
    assertEquals(STRONG | CREDENTIAL, PromptErrors.authenticators(27, true, true));
    assertEquals(STRONG | CREDENTIAL, PromptErrors.authenticators(30, true, true));
    assertEquals(WEAK | CREDENTIAL, PromptErrors.authenticators(28, false, true));
  }

  @Test
  public void statusMapsUnsupportedSeparately() {
    assertEquals("unsupported", PromptErrors.reasonForStatus(BiometricManager.BIOMETRIC_ERROR_UNSUPPORTED));
    assertEquals("unavailable", PromptErrors.reasonForStatus(BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED));
    assertEquals(null, PromptErrors.reasonForStatus(BiometricManager.BIOMETRIC_SUCCESS));
  }

  private static String chars(int count) {
    StringBuilder builder = new StringBuilder();
    for (int i = 0; i < count; i++) {
      builder.append('a');
    }
    return builder.toString();
  }

  @Test
  public void keyNamesFollowThePattern() {
    assertTrue(PromptErrors.isValidKeyName("com.example.app-key_1"));
    assertTrue(PromptErrors.isValidKeyName("a"));
    assertTrue(PromptErrors.isValidKeyName(chars(128)));
    assertFalse(PromptErrors.isValidKeyName(chars(129)));
    assertFalse(PromptErrors.isValidKeyName(""));
    assertFalse(PromptErrors.isValidKeyName(null));
    assertFalse(PromptErrors.isValidKeyName("a b"));
    assertFalse(PromptErrors.isValidKeyName("a/b"));
    assertFalse(PromptErrors.isValidKeyName("a\n"));
  }

  @Test
  public void defaultsAreStrongBiometricsOnly() {
    assertEquals(STRONG, PromptErrors.authenticators(30, true, false));
    assertTrue(PromptErrors.needsNegativeButton(PromptErrors.authenticators(30, true, false)));
  }

  @Test
  public void weakAndCredentialOptionsCombine() {
    assertEquals(WEAK, PromptErrors.authenticators(30, false, false));
    assertEquals(STRONG | CREDENTIAL, PromptErrors.authenticators(30, true, true));
    assertEquals(WEAK | CREDENTIAL, PromptErrors.authenticators(30, false, true));
    assertFalse(PromptErrors.needsNegativeButton(PromptErrors.authenticators(30, false, true)));
  }

  @Test
  public void availabilityReasonsFollowTheReference() {
    assertEquals("notEnrolled",
        PromptErrors.availabilityReason(true, BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED, BiometricManager.BIOMETRIC_SUCCESS));
    assertEquals("weakOnly",
        PromptErrors.availabilityReason(true, BiometricManager.BIOMETRIC_ERROR_HW_UNAVAILABLE, BiometricManager.BIOMETRIC_SUCCESS));
    assertEquals("weakOnly",
        PromptErrors.availabilityReason(true, BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE, BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED));
    assertEquals("noHardware",
        PromptErrors.availabilityReason(true, BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE, BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE));
    assertEquals("noHardware",
        PromptErrors.availabilityReason(false, BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE, BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE));
    assertEquals("unknown",
        PromptErrors.availabilityReason(false, BiometricManager.BIOMETRIC_ERROR_HW_UNAVAILABLE, BiometricManager.BIOMETRIC_ERROR_HW_UNAVAILABLE));
  }

  @Test
  public void biometryTypeComesFromHardwareFeatures() {
    assertEquals("none", PromptErrors.biometryType(false, true, true, true));
    assertEquals("fingerprint", PromptErrors.biometryType(true, true, false, false));
    assertEquals("face", PromptErrors.biometryType(true, false, true, false));
    assertEquals("iris", PromptErrors.biometryType(true, false, false, true));
    assertEquals("multiple", PromptErrors.biometryType(true, true, true, false));
    assertEquals("fingerprint", PromptErrors.biometryType(true, false, false, false));
  }

  @Test
  public void aliasPrefixMatchesTheReactNativeLayout() {
    assertEquals("com.kuraydev.biometricgate.key.", Biometrics.aliasPrefix("com.kuraydev.biometricgate"));
  }
}
