package com.unitybiometrics;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNotEquals;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

public class KeyErrorsMessageTest {

  @Test
  public void invalidatedKeyNamesTheEnrollmentChange() {
    assertEquals(KeyErrors.INVALIDATED_MESSAGE, KeyErrors.missingKeyMessage(true));
    assertTrue(KeyErrors.INVALIDATED_MESSAGE.contains("invalidated by a biometric enrollment change"));
  }

  @Test
  public void neverCreatedKeyIsDistinct() {
    assertEquals(KeyErrors.MISSING_MESSAGE, KeyErrors.missingKeyMessage(false));
    assertNotEquals(KeyErrors.INVALIDATED_MESSAGE, KeyErrors.MISSING_MESSAGE);
  }
}
