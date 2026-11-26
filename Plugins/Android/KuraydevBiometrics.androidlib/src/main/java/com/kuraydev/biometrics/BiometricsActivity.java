package com.kuraydev.biometrics;

import android.os.Bundle;

import androidx.annotation.Nullable;
import androidx.fragment.app.FragmentActivity;

public final class BiometricsActivity extends FragmentActivity {

  static final String EXTRA_SESSION = "com.kuraydev.biometrics.session";

  private long sessionId = -1;

  @Override
  protected void onCreate(@Nullable Bundle savedInstanceState) {
    super.onCreate(savedInstanceState);
    overridePendingTransition(0, 0);
    sessionId = getIntent().getLongExtra(EXTRA_SESSION, -1);
    if (!Biometrics.attach(this, sessionId)) {
      finish();
    }
  }

  @Override
  protected void onResume() {
    super.onResume();
    if (!isFinishing()) {
      Biometrics.start(this, sessionId);
    }
  }

  @Override
  protected void onDestroy() {
    Biometrics.detach(this, sessionId);
    super.onDestroy();
  }

  @Override
  public void finish() {
    super.finish();
    overridePendingTransition(0, 0);
  }
}
