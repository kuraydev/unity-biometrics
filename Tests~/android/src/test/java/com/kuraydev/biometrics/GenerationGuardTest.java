package com.kuraydev.biometrics;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import java.util.concurrent.atomic.AtomicBoolean;

import org.junit.Test;

public class GenerationGuardTest {

  @Test
  public void commitsWhenNothingRacedTheCreate() {
    GenerationGuard guard = new GenerationGuard();
    long token = guard.current();
    AtomicBoolean stored = new AtomicBoolean(false);
    assertTrue(guard.runIfCurrent(token, () -> stored.set(true)));
    assertTrue(stored.get());
  }

  @Test
  public void deleteDuringCreateDropsTheStaleSuccess() {
    GenerationGuard guard = new GenerationGuard();
    AtomicBoolean stored = new AtomicBoolean(false);
    long token = guard.current();
    guard.invalidateAndRun(() -> stored.set(false));
    assertFalse(guard.runIfCurrent(token, () -> stored.set(true)));
    assertFalse(stored.get());
  }

  @Test
  public void cancelAfterTimeoutDropsTheLateSuccess() {
    GenerationGuard guard = new GenerationGuard();
    long token = guard.current();
    guard.invalidate();
    AtomicBoolean stored = new AtomicBoolean(false);
    assertFalse(guard.runIfCurrent(token, () -> stored.set(true)));
    assertFalse(stored.get());
  }

  @Test
  public void aNewCreateAfterDeleteCanCommit() {
    GenerationGuard guard = new GenerationGuard();
    guard.invalidate();
    long token = guard.current();
    AtomicBoolean stored = new AtomicBoolean(false);
    assertTrue(guard.runIfCurrent(token, () -> stored.set(true)));
    assertTrue(stored.get());
  }

  @Test
  public void deleteAndCommitNeverInterleave() throws Exception {
    for (int round = 0; round < 200; round++) {
      GenerationGuard guard = new GenerationGuard();
      AtomicBoolean stored = new AtomicBoolean(false);
      long token = guard.current();
      Thread commit = new Thread(() -> guard.runIfCurrent(token, () -> stored.set(true)));
      Thread delete = new Thread(() -> guard.invalidateAndRun(() -> stored.set(false)));
      commit.start();
      delete.start();
      commit.join();
      delete.join();
      assertEquals(false, stored.get());
    }
  }
}
