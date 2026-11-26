package com.kuraydev.biometrics;

import androidx.biometric.BiometricManager;
import androidx.biometric.BiometricPrompt;

final class PromptErrors {

  private PromptErrors() {}

  static String reasonFor(int errorCode) {
    switch (errorCode) {
      case BiometricPrompt.ERROR_NEGATIVE_BUTTON:
        return "fallback";
      case BiometricPrompt.ERROR_USER_CANCELED:
      case BiometricPrompt.ERROR_CANCELED:
      case BiometricPrompt.ERROR_TIMEOUT:
        return "cancelled";
      case BiometricPrompt.ERROR_LOCKOUT:
      case BiometricPrompt.ERROR_LOCKOUT_PERMANENT:
        return "lockout";
      case BiometricPrompt.ERROR_NO_BIOMETRICS:
      case BiometricPrompt.ERROR_HW_NOT_PRESENT:
      case BiometricPrompt.ERROR_HW_UNAVAILABLE:
      case BiometricPrompt.ERROR_NO_DEVICE_CREDENTIAL:
      case BiometricPrompt.ERROR_SECURITY_UPDATE_REQUIRED:
        return "unavailable";
      default:
        return "error";
    }
  }

  static int authenticators(boolean strong, boolean allowDeviceCredential) {
    int flags = strong
        ? BiometricManager.Authenticators.BIOMETRIC_STRONG
        : BiometricManager.Authenticators.BIOMETRIC_WEAK;
    if (allowDeviceCredential) {
      flags |= BiometricManager.Authenticators.DEVICE_CREDENTIAL;
    }
    return flags;
  }

  static boolean needsNegativeButton(int authenticators) {
    return (authenticators & BiometricManager.Authenticators.DEVICE_CREDENTIAL) == 0;
  }

  static String availabilityReason(boolean strong, int status, int weakStatus) {
    if (status == BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED) {
      return "notEnrolled";
    }
    if (strong
        && (weakStatus == BiometricManager.BIOMETRIC_SUCCESS
            || weakStatus == BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED)) {
      return "weakOnly";
    }
    if (status == BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE) {
      return "noHardware";
    }
    return "unknown";
  }

  static String biometryType(boolean hasHardware, boolean fingerprint, boolean face, boolean iris) {
    if (!hasHardware) {
      return "none";
    }
    int count = 0;
    String type = "fingerprint";
    if (fingerprint) {
      count++;
      type = "fingerprint";
    }
    if (face) {
      count++;
      type = "face";
    }
    if (iris) {
      count++;
      type = "iris";
    }
    return count > 1 ? "multiple" : type;
  }
}
