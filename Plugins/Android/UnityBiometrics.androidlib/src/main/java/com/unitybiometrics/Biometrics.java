package com.unitybiometrics;

import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.biometric.BiometricManager;
import androidx.biometric.BiometricPrompt;
import androidx.core.content.ContextCompat;
import androidx.fragment.app.FragmentActivity;

import java.security.Key;
import java.security.KeyStore;
import java.util.HashMap;
import java.util.Map;
import java.util.UUID;
import java.util.concurrent.atomic.AtomicBoolean;

import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;

public final class Biometrics {

  static final String PREF_ENABLED = "enabled";
  static final String PREF_ALIAS = "keyAlias";
  static final String PREF_INVALIDATED = "invalidated";
  static final String ALIAS_SUFFIX = ".key.";
  private static final String KEYSTORE = "AndroidKeyStore";
  private static final String TRANSFORMATION = "AES/GCM/NoPadding";
  private static final int STRONG = BiometricManager.Authenticators.BIOMETRIC_STRONG;
  private static final byte[] PROOF = new byte[] {0x62, 0x69, 0x6f, 0x6d, 0x65, 0x74, 0x72, 0x69, 0x63, 0x73};

  static final class Result {
    final boolean success;
    final String reason;
    final String message;

    Result(boolean success, String reason, String message) {
      this.success = success;
      this.reason = reason;
      this.message = message;
    }
  }

  static final class Session {
    final long id;
    final BiometricsCallback callback;
    final boolean creating;
    @Nullable final String keyName;
    final long token;
    final int authenticators;
    final String title;
    final String subtitle;
    final String negativeLabel;
    final boolean negativeIsFallback;
    final AtomicBoolean settled = new AtomicBoolean(false);
    @Nullable String newAlias;
    @Nullable Cipher cipher;
    @Nullable BiometricPrompt prompt;
    @Nullable Activity host;
    @Nullable Runnable timeout;
    boolean started;

    Session(long id, BiometricsCallback callback, boolean creating, @Nullable String keyName, long token,
        int authenticators, String title, String subtitle, String fallbackLabel, String cancelLabel) {
      this.id = id;
      this.callback = callback;
      this.creating = creating;
      this.keyName = keyName;
      this.token = token;
      this.authenticators = authenticators;
      this.title = isBlank(title) ? " " : title;
      this.subtitle = subtitle == null ? "" : subtitle;
      this.negativeIsFallback = PromptErrors.negativeIsFallback(fallbackLabel);
      this.negativeLabel = PromptErrors.negativeLabel(cancelLabel, fallbackLabel);
    }
  }

  private static final Object lock = new Object();
  private static final Map<String, GenerationGuard> guards = new HashMap<>();
  private static final Handler main = new Handler(Looper.getMainLooper());
  @Nullable private static Session session;
  @Nullable private static Context appContext;
  private static long nextSessionId;

  private Biometrics() {}

  static String aliasPrefix(String keyName) {
    return keyName + ALIAS_SUFFIX;
  }

  static boolean isBlank(@Nullable String value) {
    return value == null || value.trim().isEmpty();
  }

  private static Result success() {
    return new Result(true, null, null);
  }

  private static Result failure(String reason, @Nullable String message) {
    return new Result(false, reason, message == null || message.isEmpty() ? null : message);
  }

  private static String describe(Throwable error) {
    String message = error.getMessage();
    return message == null || message.isEmpty() ? error.getClass().getSimpleName() : message;
  }

  private static GenerationGuard guardFor(String keyName) {
    synchronized (guards) {
      GenerationGuard guard = guards.get(keyName);
      if (guard == null) {
        guard = new GenerationGuard();
        guards.put(keyName, guard);
      }
      return guard;
    }
  }

  @Nullable
  static Activity currentActivity() {
    try {
      Class<?> player = Class.forName("com.unity3d.player.UnityPlayer");
      Object activity = player.getField("currentActivity").get(null);
      return activity instanceof Activity ? (Activity) activity : null;
    } catch (Throwable ignored) {
      return null;
    }
  }

  @Nullable
  private static Context context() {
    Activity activity = currentActivity();
    if (activity != null) {
      appContext = activity.getApplicationContext();
    }
    return appContext;
  }

  private static SharedPreferences prefs(Context context, String keyName) {
    return context.getSharedPreferences(keyName, Context.MODE_PRIVATE);
  }

  private static KeyStore keyStore() throws Exception {
    KeyStore store = KeyStore.getInstance(KEYSTORE);
    store.load(null);
    return store;
  }

  @Nullable
  private static SecretKey loadKey(String alias) throws Exception {
    Key key = keyStore().getKey(alias, null);
    return key instanceof SecretKey ? (SecretKey) key : null;
  }

  private static void deleteKey(@Nullable String alias) {
    if (alias == null) {
      return;
    }
    try {
      KeyStore store = keyStore();
      if (store.containsAlias(alias)) {
        store.deleteEntry(alias);
      }
    } catch (Exception ignored) {
    }
  }

  private static SecretKey generateKey(String alias) throws Exception {
    KeyGenParameterSpec.Builder builder =
        new KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
            .setKeySize(256)
            .setUserAuthenticationRequired(true);
    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
      builder.setInvalidatedByBiometricEnrollment(true);
    }
    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
      builder.setUserAuthenticationParameters(0, KeyProperties.AUTH_BIOMETRIC_STRONG);
    }
    KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, KEYSTORE);
    generator.init(builder.build());
    return generator.generateKey();
  }

  private static Cipher encryptCipher(SecretKey key) throws Exception {
    Cipher cipher = Cipher.getInstance(TRANSFORMATION);
    cipher.init(Cipher.ENCRYPT_MODE, key);
    return cipher;
  }

  private static void clearKeyState(Context context, String keyName) {
    SharedPreferences prefs = prefs(context, keyName);
    deleteKey(prefs.getString(PREF_ALIAS, null));
    prefs.edit().remove(PREF_ENABLED).remove(PREF_ALIAS).remove(PREF_INVALIDATED).commit();
  }

  private static void invalidateKeyState(Context context, String keyName) {
    clearKeyState(context, keyName);
    prefs(context, keyName).edit().putBoolean(PREF_INVALIDATED, true).commit();
  }

  private static String biometryType(Context context, boolean hasHardware) {
    PackageManager pm = context.getPackageManager();
    return PromptErrors.biometryType(
        hasHardware,
        pm.hasSystemFeature(PackageManager.FEATURE_FINGERPRINT),
        Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q && pm.hasSystemFeature(PackageManager.FEATURE_FACE),
        Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q && pm.hasSystemFeature(PackageManager.FEATURE_IRIS));
  }

  private static void safeResult(BiometricsCallback callback, Result result) {
    try {
      callback.onResult(result.success, result.reason, result.message);
    } catch (Throwable ignored) {
    }
  }

  private static void safeStatus(BiometricsCallback callback, String status) {
    try {
      callback.onStatus(status);
    } catch (Throwable ignored) {
    }
  }

  private static void safeAvailability(BiometricsCallback callback, boolean available, String type, @Nullable String reason) {
    try {
      callback.onAvailability(available, type, reason);
    } catch (Throwable ignored) {
    }
  }

  public static void getAvailability(boolean strong, BiometricsCallback callback) {
    try {
      Context context = context();
      if (context == null) {
        safeAvailability(callback, false, "none", "unknown");
        return;
      }
      if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) {
        safeAvailability(callback, false, "none", "noHardware");
        return;
      }
      BiometricManager manager = BiometricManager.from(context);
      int status = manager.canAuthenticate(strong ? STRONG : BiometricManager.Authenticators.BIOMETRIC_WEAK);
      if (status == BiometricManager.BIOMETRIC_SUCCESS) {
        safeAvailability(callback, true, biometryType(context, true), null);
        return;
      }
      int weak = strong ? manager.canAuthenticate(BiometricManager.Authenticators.BIOMETRIC_WEAK) : status;
      String reason = PromptErrors.availabilityReason(strong, status, weak);
      safeAvailability(callback, false, biometryType(context, !"noHardware".equals(reason)), reason);
    } catch (Throwable error) {
      safeAvailability(callback, false, "none", "unknown");
    }
  }

  public static void getEnrollmentKeyStatus(String keyName, BiometricsCallback callback) {
    try {
      Context context = context();
      if (context == null || isBlank(keyName)) {
        safeStatus(callback, "unavailable");
        return;
      }
      if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) {
        safeStatus(callback, "missing");
        return;
      }
      SharedPreferences prefs = prefs(context, keyName);
      boolean flag = prefs.getBoolean(PREF_ENABLED, false);
      String alias = prefs.getString(PREF_ALIAS, null);
      boolean hasKey = alias != null && keyStore().containsAlias(alias);
      if (flag && hasKey) {
        safeStatus(callback, keyStillUsable(context, keyName, alias) ? "valid" : "invalidated");
        return;
      }
      if (flag || alias != null) {
        clearKeyState(context, keyName);
      }
      safeStatus(callback, "missing");
    } catch (Throwable error) {
      safeStatus(callback, "unavailable");
    }
  }

  private static boolean keyStillUsable(Context context, String keyName, String alias) {
    try {
      SecretKey key = loadKey(alias);
      if (key == null) {
        invalidateKeyState(context, keyName);
        return false;
      }
      encryptCipher(key);
      return true;
    } catch (Exception error) {
      if (KeyErrors.isInvalidation(error)) {
        invalidateKeyState(context, keyName);
        return false;
      }
      return true;
    }
  }

  public static void deleteEnrollmentKey(String keyName, BiometricsCallback callback) {
    try {
      Context context = context();
      if (context != null && !isBlank(keyName)) {
        guardFor(keyName).invalidateAndRun(() -> clearKeyState(context, keyName));
        Session current = currentSession();
        if (current != null && keyName.equals(current.keyName)) {
          cancelSession(current, "The enrollment key was deleted");
        }
      }
    } catch (Throwable ignored) {
    }
    safeStatus(callback, "deleted");
  }

  public static void cancel() {
    Session current = currentSession();
    if (current == null) {
      return;
    }
    if (current.keyName != null) {
      guardFor(current.keyName).invalidate();
    }
    cancelSession(current, "Cancelled by the app");
  }

  public static void createEnrollmentKey(
      String keyName, String title, String subtitle, String fallbackLabel, String cancelLabel, int timeoutMs,
      BiometricsCallback callback) {
    if (!PromptErrors.isValidKeyName(keyName)) {
      safeResult(callback, failure("error", PromptErrors.KEY_NAME_MESSAGE));
      return;
    }
    Session current = begin(callback, true, keyName, STRONG, title, subtitle, fallbackLabel, cancelLabel, timeoutMs);
    if (current == null) {
      return;
    }
    try {
      Context context = context();
      if (context == null) {
        finish(current, failure("error", "No current activity"));
        return;
      }
      if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) {
        finish(current, failure("unavailable", "Android 6.0 or later is required"));
        return;
      }
      int status = BiometricManager.from(context).canAuthenticate(STRONG);
      if (status != BiometricManager.BIOMETRIC_SUCCESS) {
        finish(current, failure("unavailable", "Strong biometrics are not available (" + status + ")"));
        return;
      }
      String alias = aliasPrefix(keyName) + UUID.randomUUID();
      current.newAlias = alias;
      current.cipher = encryptCipher(generateKey(alias));
      showPrompt(current);
    } catch (Throwable error) {
      finish(current, failure("unavailable", describe(error)));
    }
  }

  public static void authenticate(
      String title,
      String subtitle,
      String fallbackLabel,
      String cancelLabel,
      int timeoutMs,
      boolean strong,
      boolean allowDeviceCredential,
      String enrollmentKey,
      BiometricsCallback callback) {
    boolean keyBound = !isBlank(enrollmentKey);
    int authenticators = keyBound
        ? STRONG
        : PromptErrors.authenticators(Build.VERSION.SDK_INT, strong, allowDeviceCredential);
    if (authenticators == PromptErrors.UNSUPPORTED) {
      safeResult(callback, failure(
          "unsupported",
          "Strong biometrics with device credential fallback is not supported on Android 9 and 10"));
      return;
    }
    if (keyBound && !PromptErrors.isValidKeyName(enrollmentKey)) {
      safeResult(callback, failure("error", PromptErrors.KEY_NAME_MESSAGE));
      return;
    }
    Session current = begin(callback, false, keyBound ? enrollmentKey : null, authenticators, title, subtitle,
        fallbackLabel, cancelLabel, timeoutMs);
    if (current == null) {
      return;
    }
    try {
      Context context = context();
      if (context == null) {
        finish(current, failure("error", "No current activity"));
        return;
      }
      if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) {
        finish(current, failure("unavailable", "Android 6.0 or later is required"));
        return;
      }
      if (keyBound) {
        prepareKeyBound(context, current, enrollmentKey);
        return;
      }
      int status = BiometricManager.from(context).canAuthenticate(authenticators);
      if (status != BiometricManager.BIOMETRIC_SUCCESS) {
        String reason = PromptErrors.reasonForStatus(status);
        finish(current, failure(reason == null ? "unavailable" : reason,
            "The requested authenticators are not available (" + status + ")"));
        return;
      }
      showPrompt(current);
    } catch (Throwable error) {
      finish(current, failure("error", describe(error)));
    }
  }

  private static void prepareKeyBound(Context context, Session current, String keyName) throws Exception {
    SharedPreferences prefs = prefs(context, keyName);
    if (!prefs.getBoolean(PREF_ENABLED, false)) {
      boolean invalidated = prefs.getBoolean(PREF_INVALIDATED, false);
      finish(current, failure(invalidated ? "invalidated" : "keyMissing", KeyErrors.missingKeyMessage(invalidated)));
      return;
    }
    String alias = prefs.getString(PREF_ALIAS, null);
    try {
      SecretKey key = alias == null ? null : loadKey(alias);
      if (key == null) {
        invalidateKeyState(context, keyName);
        finish(current, failure("invalidated", KeyErrors.INVALIDATED_MESSAGE));
        return;
      }
      current.cipher = encryptCipher(key);
    } catch (Exception keyError) {
      if (!KeyErrors.isInvalidation(keyError)) {
        throw keyError;
      }
      invalidateKeyState(context, keyName);
      finish(current, failure("invalidated", KeyErrors.INVALIDATED_MESSAGE));
      return;
    }
    int status = BiometricManager.from(context).canAuthenticate(STRONG);
    if (status == BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED) {
      invalidateKeyState(context, keyName);
      finish(current, failure("invalidated", KeyErrors.INVALIDATED_MESSAGE));
      return;
    }
    if (status != BiometricManager.BIOMETRIC_SUCCESS) {
      finish(current, failure("unavailable", "Strong biometrics are not available (" + status + ")"));
      return;
    }
    showPrompt(current);
  }

  @Nullable
  private static Session begin(BiometricsCallback callback, boolean creating, @Nullable String keyName,
      int authenticators, String title, String subtitle, String fallbackLabel, String cancelLabel, int timeoutMs) {
    Session created;
    synchronized (lock) {
      if (session != null) {
        created = null;
      } else {
        long token = keyName == null ? 0 : guardFor(keyName).current();
        nextSessionId += 1;
        created = new Session(nextSessionId, callback, creating, keyName, token, authenticators, title, subtitle,
            fallbackLabel, cancelLabel);
        session = created;
      }
    }
    if (created == null) {
      safeResult(callback, failure("busy", "Another biometric prompt is already in progress"));
      return null;
    }
    if (timeoutMs > 0) {
      final Session timed = created;
      timed.timeout = () -> {
        if (timed.keyName != null) {
          guardFor(timed.keyName).invalidate();
        }
        dismiss(timed);
        finish(timed, failure("timeout", "Biometric prompt timed out after " + timeoutMs + "ms"));
      };
      main.postDelayed(timed.timeout, timeoutMs);
    }
    return created;
  }

  @Nullable
  private static Session currentSession() {
    synchronized (lock) {
      return session;
    }
  }

  @Nullable
  static Session sessionFor(long id) {
    synchronized (lock) {
      return session != null && session.id == id && !session.settled.get() ? session : null;
    }
  }

  private static void finish(Session current, Result result) {
    if (!current.settled.compareAndSet(false, true)) {
      return;
    }
    synchronized (lock) {
      if (session == current) {
        session = null;
      }
    }
    if (current.timeout != null) {
      main.removeCallbacks(current.timeout);
    }
    if (current.creating && current.newAlias != null && !result.success) {
      deleteKey(current.newAlias);
    }
    main.post(() -> {
      Activity host = current.host;
      current.host = null;
      if (host != null && !host.isFinishing()) {
        host.finish();
      }
    });
    safeResult(current.callback, result);
  }

  private static void dismiss(Session current) {
    BiometricPrompt prompt = current.prompt;
    if (prompt != null) {
      try {
        prompt.cancelAuthentication();
      } catch (Throwable ignored) {
      }
    }
  }

  private static void cancelSession(Session current, String message) {
    main.post(() -> {
      dismiss(current);
      finish(current, failure("cancelled", message));
    });
  }

  private static void showPrompt(Session current) {
    main.post(() -> {
      if (current.settled.get()) {
        if (current.creating) {
          deleteKey(current.newAlias);
        }
        return;
      }
      try {
        Activity from = currentActivity();
        if (from == null) {
          finish(current, failure("error", "No current activity"));
          return;
        }
        if (from.isFinishing()) {
          finish(current, failure("cancelled", "The app is not in the foreground"));
          return;
        }
        Intent intent = new Intent(from, BiometricsActivity.class);
        intent.putExtra(BiometricsActivity.EXTRA_SESSION, current.id);
        from.startActivity(intent);
        from.overridePendingTransition(0, 0);
      } catch (Throwable error) {
        finish(current, failure("error", describe(error)));
      }
    });
  }

  static boolean attach(FragmentActivity activity, long id) {
    Session current = sessionFor(id);
    if (current == null) {
      return false;
    }
    try {
      current.host = activity;
      current.prompt = new BiometricPrompt(activity, ContextCompat.getMainExecutor(activity), callbackFor(current));
      return true;
    } catch (Throwable error) {
      current.host = null;
      finish(current, failure("error", describe(error)));
      return false;
    }
  }

  static void start(FragmentActivity activity, long id) {
    Session current = sessionFor(id);
    if (current == null) {
      activity.finish();
      return;
    }
    if (current.started || current.prompt == null) {
      return;
    }
    current.started = true;
    try {
      BiometricPrompt.PromptInfo.Builder info = new BiometricPrompt.PromptInfo.Builder()
          .setTitle(current.title)
          .setAllowedAuthenticators(current.authenticators)
          .setConfirmationRequired(false);
      if (PromptErrors.needsNegativeButton(current.authenticators)) {
        info.setNegativeButtonText(current.negativeLabel);
      }
      if (!current.subtitle.isEmpty()) {
        info.setSubtitle(current.subtitle);
      }
      if (current.cipher != null) {
        current.prompt.authenticate(info.build(), new BiometricPrompt.CryptoObject(current.cipher));
      } else {
        current.prompt.authenticate(info.build());
      }
    } catch (Throwable error) {
      finish(current, failure("error", describe(error)));
    }
  }

  static void detach(Activity activity, long id) {
    Session current = sessionFor(id);
    if (current == null || current.host != activity) {
      return;
    }
    if (activity.isFinishing()) {
      current.host = null;
      dismiss(current);
      finish(current, failure("cancelled", "The prompt was closed"));
    }
  }

  private static BiometricPrompt.AuthenticationCallback callbackFor(Session current) {
    return new BiometricPrompt.AuthenticationCallback() {
      @Override
      public void onAuthenticationError(int errorCode, @NonNull CharSequence errString) {
        finish(current, failure(PromptErrors.reasonFor(errorCode, current.negativeIsFallback), errString.toString()));
      }

      @Override
      public void onAuthenticationSucceeded(@NonNull BiometricPrompt.AuthenticationResult result) {
        if (current.settled.get()) {
          return;
        }
        Context context = context();
        if (current.cipher != null) {
          try {
            BiometricPrompt.CryptoObject crypto = result.getCryptoObject();
            Cipher cipher = crypto == null ? null : crypto.getCipher();
            if (cipher == null) {
              finish(current, failure("error", "The biometric result had no crypto object"));
              return;
            }
            cipher.doFinal(PROOF);
          } catch (Exception error) {
            if (!current.creating && current.keyName != null && context != null && KeyErrors.isInvalidation(error)) {
              invalidateKeyState(context, current.keyName);
              finish(current, failure("invalidated", KeyErrors.INVALIDATED_MESSAGE));
              return;
            }
            finish(current, failure("error", describe(error)));
            return;
          }
        }
        if (current.creating) {
          if (context == null || current.keyName == null) {
            finish(current, failure("error", "No application context"));
            return;
          }
          String keyName = current.keyName;
          boolean[] saved = new boolean[] {false};
          boolean committed = guardFor(keyName).runIfCurrent(current.token, () -> {
            SharedPreferences prefs = prefs(context, keyName);
            String previous = prefs.getString(PREF_ALIAS, null);
            saved[0] = prefs.edit()
                .putBoolean(PREF_ENABLED, true)
                .remove(PREF_INVALIDATED)
                .putString(PREF_ALIAS, current.newAlias)
                .commit();
            if (saved[0]) {
              if (previous != null && !previous.equals(current.newAlias)) {
                deleteKey(previous);
              }
              current.newAlias = null;
            }
          });
          if (!committed) {
            finish(current, failure("cancelled", "The request was cancelled or superseded"));
            return;
          }
          if (!saved[0]) {
            finish(current, failure("error", "Could not save the enrollment key state"));
            return;
          }
        }
        finish(current, success());
      }

      @Override
      public void onAuthenticationFailed() {
      }
    };
  }
}
