package com.kuraydev.biometrics;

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
    assertEquals("fallback", PromptErrors.reasonFor(BiometricPrompt.ERROR_NEGATIVE_BUTTON));
    assertEquals("cancelled", PromptErrors.reasonFor(BiometricPrompt.ERROR_USER_CANCELED));
    assertEquals("cancelled", PromptErrors.reasonFor(BiometricPrompt.ERROR_CANCELED));
    assertEquals("cancelled", PromptErrors.reasonFor(BiometricPrompt.ERROR_TIMEOUT));
    assertEquals("lockout", PromptErrors.reasonFor(BiometricPrompt.ERROR_LOCKOUT));
    assertEquals("lockout", PromptErrors.reasonFor(BiometricPrompt.ERROR_LOCKOUT_PERMANENT));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_NO_BIOMETRICS));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_HW_NOT_PRESENT));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_HW_UNAVAILABLE));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_NO_DEVICE_CREDENTIAL));
    assertEquals("unavailable", PromptErrors.reasonFor(BiometricPrompt.ERROR_SECURITY_UPDATE_REQUIRED));
    assertEquals("error", PromptErrors.reasonFor(BiometricPrompt.ERROR_VENDOR));
    assertEquals("error", PromptErrors.reasonFor(-42));
  }

  @Test
  public void defaultsAreStrongBiometricsOnly() {
    assertEquals(STRONG, PromptErrors.authenticators(true, false));
    assertTrue(PromptErrors.needsNegativeButton(PromptErrors.authenticators(true, false)));
  }

  @Test
  public void weakAndCredentialOptionsCombine() {
    assertEquals(WEAK, PromptErrors.authenticators(false, false));
    assertEquals(STRONG | CREDENTIAL, PromptErrors.authenticators(true, true));
    assertEquals(WEAK | CREDENTIAL, PromptErrors.authenticators(false, true));
    assertFalse(PromptErrors.needsNegativeButton(PromptErrors.authenticators(false, true)));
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
