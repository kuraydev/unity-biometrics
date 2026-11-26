package com.kuraydev.biometrics;

public interface BiometricsCallback {

  void onAvailability(boolean available, String biometryType, String reason);

  void onResult(boolean success, String reason, String message);

  void onStatus(String status);
}
