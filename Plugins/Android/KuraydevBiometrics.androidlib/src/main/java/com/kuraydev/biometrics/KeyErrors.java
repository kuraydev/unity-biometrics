package com.kuraydev.biometrics;

import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.security.keystore.UserNotAuthenticatedException;

import java.security.InvalidKeyException;
import java.security.UnrecoverableKeyException;

final class KeyErrors {

  private KeyErrors() {}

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
