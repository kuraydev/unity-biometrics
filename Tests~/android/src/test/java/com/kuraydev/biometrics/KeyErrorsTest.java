package com.kuraydev.biometrics;

import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.security.keystore.UserNotAuthenticatedException;

import java.security.InvalidKeyException;
import java.security.UnrecoverableKeyException;

import javax.crypto.IllegalBlockSizeException;

import org.junit.Test;

public class KeyErrorsTest {

  @Test
  public void permanentInvalidationIsInvalidation() {
    assertTrue(KeyErrors.isInvalidation(new KeyPermanentlyInvalidatedException()));
  }

  @Test
  public void unrecoverableKeyFromGetKeyIsInvalidation() {
    assertTrue(KeyErrors.isInvalidation(new UnrecoverableKeyException("Failed to obtain information about key")));
  }

  @Test
  public void wrappedInvalidationFromDoFinalIsInvalidation() {
    IllegalBlockSizeException doFinal = new IllegalBlockSizeException("doFinal failed");
    doFinal.initCause(new KeyPermanentlyInvalidatedException());
    assertTrue(KeyErrors.isInvalidation(doFinal));
  }

  @Test
  public void plainInvalidKeyIsInvalidation() {
    assertTrue(KeyErrors.isInvalidation(new InvalidKeyException("key unusable")));
  }

  @Test
  public void userNotAuthenticatedIsNotInvalidation() {
    assertFalse(KeyErrors.isInvalidation(new UserNotAuthenticatedException()));
  }

  @Test
  public void unrelatedErrorsAreNotInvalidation() {
    assertFalse(KeyErrors.isInvalidation(new IllegalStateException("busy")));
    assertFalse(KeyErrors.isInvalidation(new IllegalBlockSizeException("no cause")));
    assertFalse(KeyErrors.isInvalidation(null));
  }
}
