#import <UIKit/UIKit.h>

extern "C" {

int BiometricsDemo_PrefersDark(void)
{
  UITraitCollection *traits = UITraitCollection.currentTraitCollection;
  UIWindow *window = UIApplication.sharedApplication.delegate.window;
  if (window != nil) {
    traits = window.traitCollection;
  }
  return traits.userInterfaceStyle == UIUserInterfaceStyleDark ? 1 : 0;
}

int BiometricsDemo_ReduceMotion(void)
{
  return UIAccessibilityIsReduceMotionEnabled() ? 1 : 0;
}

}
