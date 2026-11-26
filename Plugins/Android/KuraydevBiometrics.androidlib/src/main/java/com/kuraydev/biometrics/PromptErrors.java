package com.kuraydev.biometrics;

import androidx.biometric.BiometricManager;
import androidx.biometric.BiometricPrompt;

import java.util.regex.Pattern;

final class PromptErrors {

  static final int UNSUPPORTED = -1;
  static final String DEFAULT_NEGATIVE_LABEL = "Cancel";
  static final String KEY_NAME_MESSAGE = "Key name must be 1-128 characters of A-Z, a-z, 0-9, '.', '_' or '-'";

  private static final Pattern KEY_NAME = Pattern.compile("^[A-Za-z0-9._-]{1,128}$");

  private PromptErrors() {}

  static boolean isValidKeyName(String name) {
    return name != null && KEY_NAME.matcher(name).matches();
  }

  static boolean isBlank(String value) {
    return value == null || value.trim().isEmpty();
  }

  static boolean negativeIsFallback(String fallbackLabel) {
    return !isBlank(fallbackLabel);
  }

  static String negativeLabel(String cancelLabel, String fallbackLabel) {
    if (!isBlank(fallbackLabel)) {
      return fallbackLabel;
    }
    if (!isBlank(cancelLabel)) {
      return cancelLabel;
    }
    return DEFAULT_NEGATIVE_LABEL;
  }

  static String reasonForStatus(int status) {
    switch (status) {
      case BiometricManager.BIOMETRIC_SUCCESS:
        return null;
      case BiometricManager.BIOMETRIC_ERROR_UNSUPPORTED:
        return "unsupported";
      default:
        return "unavailable";
    }
  }

  static String reasonFor(int errorCode, boolean negativeIsFallback) {
    switch (errorCode) {
      case BiometricPrompt.ERROR_NEGATIVE_BUTTON:
        return negativeIsFallback ? "fallback" : "cancelled";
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

  static int authenticators(int sdk, boolean strong, boolean allowDeviceCredential) {
    int flags = strong
        ? BiometricManager.Authenticators.BIOMETRIC_STRONG
        : BiometricManager.Authenticators.BIOMETRIC_WEAK;
    if (!allowDeviceCredential) {
      return flags;
    }
    if (strong && sdk >= 28 && sdk <= 29) {
      return UNSUPPORTED;
    }
    return flags | BiometricManager.Authenticators.DEVICE_CREDENTIAL;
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
