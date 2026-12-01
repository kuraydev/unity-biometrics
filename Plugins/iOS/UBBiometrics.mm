#import <Foundation/Foundation.h>
#import <LocalAuthentication/LocalAuthentication.h>
#import <Security/Security.h>

typedef void (*UBBiometricsAvailabilityCallback)(int requestId, int available, const char *biometryType, const char *reason);
typedef void (*UBBiometricsResultCallback)(int requestId, int success, const char *reason, const char *message);
typedef void (*UBBiometricsStatusCallback)(int requestId, const char *status);

static NSString *const UBKeychainAccount = @"policyDomainState";
static NSString *const UBEnabledSuffix = @".enabled";
static NSString *const UBInvalidatedSuffix = @".invalidated";
static NSString *const UBInvalidatedMessage = @"The enrollment key was invalidated by a biometric enrollment change";
static const LAPolicy UBBiometricPolicy = LAPolicyDeviceOwnerAuthenticationWithBiometrics;

@interface UBBiometricsOutcome : NSObject
@property(nonatomic, assign) BOOL success;
@property(nonatomic, copy) NSString *reason;
@property(nonatomic, copy) NSString *message;
@end

@implementation UBBiometricsOutcome
@end

static UBBiometricsOutcome *UBSuccess(void)
{
  UBBiometricsOutcome *outcome = [UBBiometricsOutcome new];
  outcome.success = YES;
  return outcome;
}

static UBBiometricsOutcome *UBFailure(NSString *reason, NSString *message)
{
  UBBiometricsOutcome *outcome = [UBBiometricsOutcome new];
  outcome.success = NO;
  outcome.reason = reason;
  outcome.message = message.length > 0 ? message : nil;
  return outcome;
}

static NSString *UBString(const char *value)
{
  if (value == NULL) {
    return @"";
  }
  NSString *string = [NSString stringWithUTF8String:value];
  return string ?: @"";
}

static BOOL UBIsValidKeyName(NSString *name)
{
  NSUInteger length = name.length;
  if (length == 0 || length > 128) {
    return NO;
  }
  for (NSUInteger index = 0; index < length; index++) {
    unichar c = [name characterAtIndex:index];
    BOOL allowed = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' ||
                   c == '_' || c == '-';
    if (!allowed) {
      return NO;
    }
  }
  return YES;
}

static void UBDeliverResult(UBBiometricsResultCallback callback, int requestId, UBBiometricsOutcome *outcome)
{
  if (callback == NULL) {
    return;
  }
  dispatch_async(dispatch_get_main_queue(), ^{
    callback(requestId, outcome.success ? 1 : 0, outcome.reason.UTF8String, outcome.message.UTF8String);
  });
}

static void UBDeliverStatus(UBBiometricsStatusCallback callback, int requestId, NSString *status)
{
  if (callback == NULL) {
    return;
  }
  dispatch_async(dispatch_get_main_queue(), ^{
    callback(requestId, status.UTF8String);
  });
}

static void UBDeliverAvailability(UBBiometricsAvailabilityCallback callback, int requestId, BOOL available,
                                  NSString *biometryType, NSString *reason)
{
  if (callback == NULL) {
    return;
  }
  dispatch_async(dispatch_get_main_queue(), ^{
    callback(requestId, available ? 1 : 0, biometryType.UTF8String, reason.UTF8String);
  });
}

static NSString *UBBiometryTypeName(LAContext *context)
{
  LABiometryType type = context.biometryType;
  if (type == LABiometryTypeFaceID) {
    return @"faceID";
  }
  if (type == LABiometryTypeTouchID) {
    return @"touchID";
  }
  if (@available(iOS 17.0, *)) {
    if (type == LABiometryTypeOpticID) {
      return @"opticID";
    }
  }
  return @"none";
}

static UBBiometricsOutcome *UBFailureFromError(NSError *error)
{
  NSString *message = error.localizedDescription;
  if (![error.domain isEqualToString:LAErrorDomain]) {
    return UBFailure(@"error", message);
  }
  switch (error.code) {
    case LAErrorUserCancel:
    case LAErrorSystemCancel:
    case LAErrorAppCancel:
    case LAErrorInvalidContext:
      return UBFailure(@"cancelled", message);
    case LAErrorUserFallback:
      return UBFailure(@"fallback", message);
    case LAErrorAuthenticationFailed:
      return UBFailure(@"failed", message);
    case LAErrorBiometryLockout:
      return UBFailure(@"lockout", message);
    case LAErrorBiometryNotAvailable:
    case LAErrorBiometryNotEnrolled:
    case LAErrorPasscodeNotSet:
      return UBFailure(@"unavailable", message);
    default:
      return UBFailure(@"error", message);
  }
}

static NSDictionary *UBKeychainQuery(NSString *keyName)
{
  return @{
    (__bridge id)kSecClass : (__bridge id)kSecClassGenericPassword,
    (__bridge id)kSecAttrService : keyName,
    (__bridge id)kSecAttrAccount : UBKeychainAccount,
  };
}

static NSString *UBEnabledDefaultsKey(NSString *keyName)
{
  return [keyName stringByAppendingString:UBEnabledSuffix];
}

static NSData *UBReadStoredState(NSString *keyName, OSStatus *outStatus)
{
  NSMutableDictionary *query = [UBKeychainQuery(keyName) mutableCopy];
  query[(__bridge id)kSecReturnData] = @YES;
  query[(__bridge id)kSecMatchLimit] = (__bridge id)kSecMatchLimitOne;
  CFTypeRef result = NULL;
  OSStatus status = SecItemCopyMatching((__bridge CFDictionaryRef)query, &result);
  if (outStatus != NULL) {
    *outStatus = status;
  }
  if (status != errSecSuccess || result == NULL) {
    if (result != NULL) {
      CFRelease(result);
    }
    return nil;
  }
  id object = CFBridgingRelease(result);
  if (![object isKindOfClass:[NSData class]] || [(NSData *)object length] == 0) {
    return nil;
  }
  return object;
}

static BOOL UBWriteStoredState(NSString *keyName, NSData *state)
{
  SecItemDelete((__bridge CFDictionaryRef)UBKeychainQuery(keyName));
  NSMutableDictionary *item = [UBKeychainQuery(keyName) mutableCopy];
  item[(__bridge id)kSecValueData] = state;
  item[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly;
  return SecItemAdd((__bridge CFDictionaryRef)item, NULL) == errSecSuccess;
}

static NSString *UBInvalidatedDefaultsKey(NSString *keyName)
{
  return [keyName stringByAppendingString:UBInvalidatedSuffix];
}

static void UBClearKeyState(NSString *keyName)
{
  SecItemDelete((__bridge CFDictionaryRef)UBKeychainQuery(keyName));
  [[NSUserDefaults standardUserDefaults] removeObjectForKey:UBEnabledDefaultsKey(keyName)];
  [[NSUserDefaults standardUserDefaults] removeObjectForKey:UBInvalidatedDefaultsKey(keyName)];
}

static void UBInvalidateKeyState(NSString *keyName)
{
  UBClearKeyState(keyName);
  [[NSUserDefaults standardUserDefaults] setBool:YES forKey:UBInvalidatedDefaultsKey(keyName)];
}

static BOOL UBInvalidatedFlag(NSString *keyName)
{
  return [[NSUserDefaults standardUserDefaults] boolForKey:UBInvalidatedDefaultsKey(keyName)];
}

static BOOL UBEnabledFlag(NSString *keyName)
{
  return [[NSUserDefaults standardUserDefaults] boolForKey:UBEnabledDefaultsKey(keyName)];
}

static NSData *UBDomainState(LAContext *context)
{
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"
  NSData *state = context.evaluatedPolicyDomainState;
#pragma clang diagnostic pop
  return state.length > 0 ? state : nil;
}

static NSString *UBLocalizedReason(NSString *title, NSString *subtitle)
{
  if (subtitle.length > 0 && title.length > 0) {
    return [NSString stringWithFormat:@"%@\n%@", title, subtitle];
  }
  if (title.length > 0) {
    return title;
  }
  return subtitle.length > 0 ? subtitle : @" ";
}

static LAContext *UBMakeContext(NSString *fallbackLabel, NSString *cancelLabel, BOOL allowDeviceCredential)
{
  LAContext *context = [LAContext new];
  if (fallbackLabel.length > 0) {
    context.localizedFallbackTitle = fallbackLabel;
  } else {
    context.localizedFallbackTitle = allowDeviceCredential ? nil : @"";
  }
  if (cancelLabel.length > 0) {
    context.localizedCancelTitle = cancelLabel;
  }
  return context;
}

@interface UBBiometrics : NSObject
+ (instancetype)shared;
@end

@implementation UBBiometrics {
  LAContext *_activeContext;
  NSString *_activeKeyName;
  NSMutableDictionary<NSString *, NSNumber *> *_generations;
}

+ (instancetype)shared
{
  static UBBiometrics *instance;
  static dispatch_once_t once;
  dispatch_once(&once, ^{
    instance = [UBBiometrics new];
  });
  return instance;
}

- (instancetype)init
{
  if ((self = [super init])) {
    _generations = [NSMutableDictionary new];
  }
  return self;
}

- (BOOL)beginPrompt:(LAContext *)context keyName:(NSString *)keyName
{
  @synchronized(self) {
    if (_activeContext != nil) {
      return NO;
    }
    _activeContext = context;
    _activeKeyName = [keyName copy];
    return YES;
  }
}

- (void)endPrompt:(LAContext *)context
{
  @synchronized(self) {
    if (_activeContext == context) {
      _activeContext = nil;
      _activeKeyName = nil;
    }
  }
}

- (NSUInteger)generationFor:(NSString *)keyName
{
  @synchronized(self) {
    return [_generations[keyName] unsignedIntegerValue];
  }
}

- (void)bumpGenerationFor:(NSString *)keyName
{
  @synchronized(self) {
    _generations[keyName] = @([_generations[keyName] unsignedIntegerValue] + 1);
  }
}

- (void)cancel
{
  LAContext *context = nil;
  @synchronized(self) {
    context = _activeContext;
    if (_activeKeyName != nil) {
      [self bumpGenerationFor:_activeKeyName];
    }
  }
  [context invalidate];
}

- (void)deleteKey:(NSString *)keyName
{
  LAContext *context = nil;
  @synchronized(self) {
    [self bumpGenerationFor:keyName];
    UBClearKeyState(keyName);
    if (_activeContext != nil && [_activeKeyName isEqualToString:keyName]) {
      context = _activeContext;
    }
  }
  [context invalidate];
}

- (NSDictionary *)availability
{
  LAContext *context = [LAContext new];
  NSError *error = nil;
  BOOL available = [context canEvaluatePolicy:UBBiometricPolicy error:&error];
  NSString *biometryType = UBBiometryTypeName(context);
  if (available) {
    return @{@"available" : @YES, @"biometryType" : biometryType};
  }
  NSString *reason = @"unknown";
  switch (error.code) {
    case LAErrorBiometryNotEnrolled:
    case LAErrorPasscodeNotSet:
      reason = @"notEnrolled";
      break;
    case LAErrorBiometryLockout:
      reason = @"lockout";
      break;
    case LAErrorBiometryNotAvailable:
      reason = [biometryType isEqualToString:@"none"] ? @"noHardware" : @"unknown";
      break;
    default:
      break;
  }
  return @{@"available" : @NO, @"biometryType" : biometryType, @"reason" : reason};
}

- (NSString *)statusFor:(NSString *)keyName
{
  BOOL flag = UBEnabledFlag(keyName);
  OSStatus status = errSecSuccess;
  NSData *state = UBReadStoredState(keyName, &status);
  if (flag && state != nil) {
    return [self clearIfEnrollmentChanged:state keyName:keyName] ? @"invalidated" : @"valid";
  }
  if (status == errSecInteractionNotAllowed) {
    return @"unavailable";
  }
  if (flag || state != nil) {
    UBClearKeyState(keyName);
  }
  return @"missing";
}

- (BOOL)clearIfEnrollmentChanged:(NSData *)stored keyName:(NSString *)keyName
{
  LAContext *context = [LAContext new];
  NSError *error = nil;
  BOOL changed = NO;
  if ([context canEvaluatePolicy:UBBiometricPolicy error:&error]) {
    NSData *current = UBDomainState(context);
    changed = current != nil && ![current isEqualToData:stored];
  } else {
    changed = error.code == LAErrorBiometryNotEnrolled;
  }
  if (changed) {
    UBInvalidateKeyState(keyName);
  }
  return changed;
}

- (UBBiometricsOutcome *)commitKey:(NSString *)keyName state:(NSData *)state generation:(NSUInteger)generation
{
  @synchronized(self) {
    if (generation != [self generationFor:keyName]) {
      return UBFailure(@"cancelled", @"The request was cancelled or superseded");
    }
    if (!UBWriteStoredState(keyName, state)) {
      return UBFailure(@"error", @"Could not store the biometric enrollment state");
    }
    [[NSUserDefaults standardUserDefaults] setBool:YES forKey:UBEnabledDefaultsKey(keyName)];
    [[NSUserDefaults standardUserDefaults] removeObjectForKey:UBInvalidatedDefaultsKey(keyName)];
    return UBSuccess();
  }
}

- (void)createKey:(NSString *)keyName
            title:(NSString *)title
         subtitle:(NSString *)subtitle
    fallbackLabel:(NSString *)fallbackLabel
      cancelLabel:(NSString *)cancelLabel
       completion:(void (^)(UBBiometricsOutcome *))completion
{
  LAContext *context = UBMakeContext(fallbackLabel, cancelLabel, NO);
  NSError *error = nil;
  if (![context canEvaluatePolicy:UBBiometricPolicy error:&error]) {
    if (error.code == LAErrorBiometryLockout) {
      completion(UBFailure(@"lockout", error.localizedDescription));
    } else {
      completion(UBFailure(@"unavailable", error.localizedDescription));
    }
    return;
  }
  if (![self beginPrompt:context keyName:keyName]) {
    completion(UBFailure(@"busy", @"Another biometric prompt is already in progress"));
    return;
  }
  NSUInteger generation = [self generationFor:keyName];
  __weak UBBiometrics *weakSelf = self;
  [context evaluatePolicy:UBBiometricPolicy
          localizedReason:UBLocalizedReason(title, subtitle)
                    reply:^(BOOL success, NSError *_Nullable evaluateError) {
                      UBBiometrics *strongSelf = weakSelf;
                      [strongSelf endPrompt:context];
                      if (!success) {
                        completion(UBFailureFromError(evaluateError));
                        return;
                      }
                      NSData *state = UBDomainState(context);
                      if (state == nil) {
                        completion(UBFailure(@"error", @"Biometric enrollment state is unavailable"));
                        return;
                      }
                      if (strongSelf == nil) {
                        completion(UBFailure(@"cancelled", @"The plugin was released"));
                        return;
                      }
                      completion([strongSelf commitKey:keyName state:state generation:generation]);
                    }];
}

- (void)authenticateWithTitle:(NSString *)title
                     subtitle:(NSString *)subtitle
                fallbackLabel:(NSString *)fallbackLabel
                  cancelLabel:(NSString *)cancelLabel
        allowDeviceCredential:(BOOL)allowDeviceCredential
                enrollmentKey:(NSString *)keyName
                   completion:(void (^)(UBBiometricsOutcome *))completion
{
  BOOL keyBound = keyName.length > 0;
  NSData *stored = nil;
  if (keyBound) {
    if (!UBEnabledFlag(keyName)) {
      if (UBInvalidatedFlag(keyName)) {
        completion(UBFailure(@"invalidated", UBInvalidatedMessage));
      } else {
        completion(UBFailure(@"keyMissing", @"No enrollment key with this name"));
      }
      return;
    }
    OSStatus status = errSecSuccess;
    stored = UBReadStoredState(keyName, &status);
    if (stored == nil) {
      if (status == errSecInteractionNotAllowed) {
        completion(UBFailure(@"error", @"The keychain is not accessible right now"));
      } else {
        UBInvalidateKeyState(keyName);
        completion(UBFailure(@"invalidated", UBInvalidatedMessage));
      }
      return;
    }
  }
  BOOL useCredential = allowDeviceCredential && !keyBound;
  LAPolicy policy = useCredential ? LAPolicyDeviceOwnerAuthentication : UBBiometricPolicy;
  LAContext *context = UBMakeContext(fallbackLabel, cancelLabel, useCredential);
  NSError *error = nil;
  if (![context canEvaluatePolicy:policy error:&error]) {
    if (error.code == LAErrorBiometryLockout) {
      completion(UBFailure(@"lockout", error.localizedDescription));
    } else if (keyBound && error.code == LAErrorBiometryNotEnrolled) {
      UBInvalidateKeyState(keyName);
      completion(UBFailure(@"invalidated", UBInvalidatedMessage));
    } else {
      completion(UBFailure(@"unavailable", error.localizedDescription));
    }
    return;
  }
  if (keyBound) {
    NSData *current = UBDomainState(context);
    if (current != nil && ![current isEqualToData:stored]) {
      UBInvalidateKeyState(keyName);
      completion(UBFailure(@"invalidated", UBInvalidatedMessage));
      return;
    }
  }
  if (![self beginPrompt:context keyName:keyBound ? keyName : nil]) {
    completion(UBFailure(@"busy", @"Another biometric prompt is already in progress"));
    return;
  }
  __weak UBBiometrics *weakSelf = self;
  [context evaluatePolicy:policy
          localizedReason:UBLocalizedReason(title, subtitle)
                    reply:^(BOOL success, NSError *_Nullable evaluateError) {
                      [weakSelf endPrompt:context];
                      if (!success) {
                        completion(UBFailureFromError(evaluateError));
                        return;
                      }
                      if (keyBound) {
                        NSData *after = UBDomainState(context);
                        if (after == nil || ![after isEqualToData:stored]) {
                          UBInvalidateKeyState(keyName);
                          completion(UBFailure(@"invalidated", UBInvalidatedMessage));
                          return;
                        }
                      }
                      completion(UBSuccess());
                    }];
}

@end

extern "C" {

void UBBiometrics_GetAvailability(int requestId, UBBiometricsAvailabilityCallback callback)
{
  @try {
    NSDictionary *availability = [[UBBiometrics shared] availability];
    UBDeliverAvailability(callback, requestId, [availability[@"available"] boolValue], availability[@"biometryType"],
                          availability[@"reason"]);
  } @catch (NSException *exception) {
    UBDeliverAvailability(callback, requestId, NO, @"none", @"unknown");
  }
}

void UBBiometrics_Authenticate(int requestId, const char *title, const char *subtitle, const char *fallbackLabel,
                               const char *cancelLabel, int allowDeviceCredential, const char *enrollmentKey,
                               UBBiometricsResultCallback callback)
{
  @try {
    [[UBBiometrics shared] authenticateWithTitle:UBString(title)
                                        subtitle:UBString(subtitle)
                                   fallbackLabel:UBString(fallbackLabel)
                                     cancelLabel:UBString(cancelLabel)
                           allowDeviceCredential:allowDeviceCredential != 0
                                   enrollmentKey:UBString(enrollmentKey)
                                      completion:^(UBBiometricsOutcome *outcome) {
                                        UBDeliverResult(callback, requestId, outcome);
                                      }];
  } @catch (NSException *exception) {
    UBDeliverResult(callback, requestId, UBFailure(@"error", exception.reason));
  }
}

void UBBiometrics_CreateEnrollmentKey(int requestId, const char *keyName, const char *title, const char *subtitle,
                                      const char *fallbackLabel, const char *cancelLabel,
                                      UBBiometricsResultCallback callback)
{
  @try {
    NSString *name = UBString(keyName);
    if (!UBIsValidKeyName(name)) {
      UBDeliverResult(callback, requestId,
                      UBFailure(@"error", @"Key name must be 1-128 characters of A-Z, a-z, 0-9, '.', '_' or '-'"));
      return;
    }
    [[UBBiometrics shared] createKey:name
                               title:UBString(title)
                            subtitle:UBString(subtitle)
                       fallbackLabel:UBString(fallbackLabel)
                         cancelLabel:UBString(cancelLabel)
                          completion:^(UBBiometricsOutcome *outcome) {
                            UBDeliverResult(callback, requestId, outcome);
                          }];
  } @catch (NSException *exception) {
    UBDeliverResult(callback, requestId, UBFailure(@"error", exception.reason));
  }
}

void UBBiometrics_GetEnrollmentKeyStatus(int requestId, const char *keyName, UBBiometricsStatusCallback callback)
{
  @try {
    NSString *name = UBString(keyName);
    if (!UBIsValidKeyName(name)) {
      UBDeliverStatus(callback, requestId, @"unavailable");
      return;
    }
    UBDeliverStatus(callback, requestId, [[UBBiometrics shared] statusFor:name]);
  } @catch (NSException *exception) {
    UBDeliverStatus(callback, requestId, @"unavailable");
  }
}

void UBBiometrics_DeleteEnrollmentKey(int requestId, const char *keyName, UBBiometricsStatusCallback callback)
{
  @try {
    NSString *name = UBString(keyName);
    if (UBIsValidKeyName(name)) {
      [[UBBiometrics shared] deleteKey:name];
    }
  } @catch (NSException *exception) {
  }
  UBDeliverStatus(callback, requestId, @"deleted");
}

void UBBiometrics_Cancel(void)
{
  @try {
    [[UBBiometrics shared] cancel];
  } @catch (NSException *exception) {
  }
}

}
