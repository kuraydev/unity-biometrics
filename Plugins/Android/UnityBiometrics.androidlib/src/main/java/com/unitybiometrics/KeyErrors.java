package com.unitybiometrics;

import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.security.keystore.UserNotAuthenticatedException;

import java.security.InvalidKeyException;
import java.security.UnrecoverableKeyException;

final class KeyErrors {

  static final String INVALIDATED_MESSAGE = "The enrollment key was invalidated by a biometric enrollment change";
  static final String MISSING_MESSAGE = "No enrollment key with this name";

  private KeyErrors() {}

  static String missingKeyMessage(boolean invalidated) {
    return invalidated ? INVALIDATED_MESSAGE : MISSING_MESSAGE;
  }

  static boolean isInvalidation(Throwable error) {
    Throwable cursor = error;
    int depth = 0;
    while (cursor != null && depth < 8) {
      if (cursor instanceof KeyPermanentlyInvalidatedException
          || cursor instanceof UnrecoverableKeyException) {
        return true;
      }
      if (cursor instanceof InvalidKeyException && !(cursor instanceof UserNotAuthenticatedException)) {
        return true;
      }
      if (cursor.getCause() == cursor) {
        break;
      }
      cursor = cursor.getCause();
      depth++;
    }
    return false;
  }
}
