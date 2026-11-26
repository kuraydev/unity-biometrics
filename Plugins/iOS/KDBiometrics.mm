#import <Foundation/Foundation.h>
#import <LocalAuthentication/LocalAuthentication.h>
#import <Security/Security.h>

typedef void (*KDBiometricsAvailabilityCallback)(int requestId, int available, const char *biometryType, const char *reason);
typedef void (*KDBiometricsResultCallback)(int requestId, int success, const char *reason, const char *message);
typedef void (*KDBiometricsStatusCallback)(int requestId, const char *status);

static NSString *const KDKeychainAccount = @"policyDomainState";
static NSString *const KDEnabledSuffix = @".enabled";
static const LAPolicy KDBiometricPolicy = LAPolicyDeviceOwnerAuthenticationWithBiometrics;

@interface KDBiometricsOutcome : NSObject
@property(nonatomic, assign) BOOL success;
@property(nonatomic, copy) NSString *reason;
@property(nonatomic, copy) NSString *message;
@end

@implementation KDBiometricsOutcome
@end

static KDBiometricsOutcome *KDSuccess(void)
{
  KDBiometricsOutcome *outcome = [KDBiometricsOutcome new];
  outcome.success = YES;
  return outcome;
}

static KDBiometricsOutcome *KDFailure(NSString *reason, NSString *message)
{
  KDBiometricsOutcome *outcome = [KDBiometricsOutcome new];
  outcome.success = NO;
  outcome.reason = reason;
  outcome.message = message.length > 0 ? message : nil;
  return outcome;
}

static NSString *KDString(const char *value)
{
  if (value == NULL) {
    return @"";
  }
  NSString *string = [NSString stringWithUTF8String:value];
  return string ?: @"";
}

static BOOL KDIsValidKeyName(NSString *name)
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

static void KDDeliverResult(KDBiometricsResultCallback callback, int requestId, KDBiometricsOutcome *outcome)
{
  if (callback == NULL) {
    return;
  }
  dispatch_async(dispatch_get_main_queue(), ^{
    callback(requestId, outcome.success ? 1 : 0, outcome.reason.UTF8String, outcome.message.UTF8String);
  });
}

static void KDDeliverStatus(KDBiometricsStatusCallback callback, int requestId, NSString *status)
{
  if (callback == NULL) {
    return;
  }
  dispatch_async(dispatch_get_main_queue(), ^{
    callback(requestId, status.UTF8String);
  });
}

static void KDDeliverAvailability(KDBiometricsAvailabilityCallback callback, int requestId, BOOL available,
                                  NSString *biometryType, NSString *reason)
{
  if (callback == NULL) {
    return;
  }
  dispatch_async(dispatch_get_main_queue(), ^{
    callback(requestId, available ? 1 : 0, biometryType.UTF8String, reason.UTF8String);
  });
}

static NSString *KDBiometryTypeName(LAContext *context)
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

static KDBiometricsOutcome *KDFailureFromError(NSError *error)
{
  NSString *message = error.localizedDescription;
  if (![error.domain isEqualToString:LAErrorDomain]) {
    return KDFailure(@"error", message);
  }
  switch (error.code) {
    case LAErrorUserCancel:
    case LAErrorSystemCancel:
    case LAErrorAppCancel:
    case LAErrorInvalidContext:
      return KDFailure(@"cancelled", message);
    case LAErrorUserFallback:
      return KDFailure(@"fallback", message);
    case LAErrorBiometryLockout:
      return KDFailure(@"lockout", message);
    case LAErrorBiometryNotAvailable:
    case LAErrorBiometryNotEnrolled:
    case LAErrorPasscodeNotSet:
      return KDFailure(@"unavailable", message);
    default:
      return KDFailure(@"error", message);
  }
}

static NSDictionary *KDKeychainQuery(NSString *keyName)
{
  return @{
    (__bridge id)kSecClass : (__bridge id)kSecClassGenericPassword,
    (__bridge id)kSecAttrService : keyName,
    (__bridge id)kSecAttrAccount : KDKeychainAccount,
  };
}

static NSString *KDEnabledDefaultsKey(NSString *keyName)
{
  return [keyName stringByAppendingString:KDEnabledSuffix];
}

static NSData *KDReadStoredState(NSString *keyName, OSStatus *outStatus)
{
  NSMutableDictionary *query = [KDKeychainQuery(keyName) mutableCopy];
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

static BOOL KDWriteStoredState(NSString *keyName, NSData *state)
{
  SecItemDelete((__bridge CFDictionaryRef)KDKeychainQuery(keyName));
  NSMutableDictionary *item = [KDKeychainQuery(keyName) mutableCopy];
  item[(__bridge id)kSecValueData] = state;
  item[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly;
  return SecItemAdd((__bridge CFDictionaryRef)item, NULL) == errSecSuccess;
}

static void KDClearKeyState(NSString *keyName)
{
  SecItemDelete((__bridge CFDictionaryRef)KDKeychainQuery(keyName));
  [[NSUserDefaults standardUserDefaults] removeObjectForKey:KDEnabledDefaultsKey(keyName)];
}

static BOOL KDEnabledFlag(NSString *keyName)
{
  return [[NSUserDefaults standardUserDefaults] boolForKey:KDEnabledDefaultsKey(keyName)];
}

static NSData *KDDomainState(LAContext *context)
{
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"
  NSData *state = context.evaluatedPolicyDomainState;
#pragma clang diagnostic pop
  return state.length > 0 ? state : nil;
}

static NSString *KDLocalizedReason(NSString *title, NSString *subtitle)
{
  if (subtitle.length > 0 && title.length > 0) {
    return [NSString stringWithFormat:@"%@\n%@", title, subtitle];
  }
  if (title.length > 0) {
    return title;
  }
  return subtitle.length > 0 ? subtitle : @" ";
}

static LAContext *KDMakeContext(NSString *fallbackLabel, NSString *cancelLabel, BOOL allowDeviceCredential)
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

@interface KDBiometrics : NSObject
+ (instancetype)shared;
@end

@implementation KDBiometrics {
  LAContext *_activeContext;
  NSString *_activeKeyName;
  NSMutableDictionary<NSString *, NSNumber *> *_generations;
}

+ (instancetype)shared
{
  static KDBiometrics *instance;
  static dispatch_once_t once;
  dispatch_once(&once, ^{
    instance = [KDBiometrics new];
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
    KDClearKeyState(keyName);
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
  BOOL available = [context canEvaluatePolicy:KDBiometricPolicy error:&error];
  NSString *biometryType = KDBiometryTypeName(context);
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
  BOOL flag = KDEnabledFlag(keyName);
  OSStatus status = errSecSuccess;
  NSData *state = KDReadStoredState(keyName, &status);
  if (flag && state != nil) {
    return [self clearIfEnrollmentChanged:state keyName:keyName] ? @"invalidated" : @"valid";
  }
  if (status == errSecInteractionNotAllowed) {
    return @"unavailable";
  }
  if (flag || state != nil) {
    KDClearKeyState(keyName);
  }
  return @"missing";
}

- (BOOL)clearIfEnrollmentChanged:(NSData *)stored keyName:(NSString *)keyName
{
  LAContext *context = [LAContext new];
  NSError *error = nil;
  BOOL changed = NO;
  if ([context canEvaluatePolicy:KDBiometricPolicy error:&error]) {
    NSData *current = KDDomainState(context);
    changed = current != nil && ![current isEqualToData:stored];
  } else {
    changed = error.code == LAErrorBiometryNotEnrolled;
  }
  if (changed) {
    KDClearKeyState(keyName);
  }
  return changed;
}

- (KDBiometricsOutcome *)commitKey:(NSString *)keyName state:(NSData *)state generation:(NSUInteger)generation
{
  @synchronized(self) {
    if (generation != [self generationFor:keyName]) {
      return KDFailure(@"cancelled", @"The request was cancelled or superseded");
    }
    if (!KDWriteStoredState(keyName, state)) {
      return KDFailure(@"error", @"Could not store the biometric enrollment state");
    }
    [[NSUserDefaults standardUserDefaults] setBool:YES forKey:KDEnabledDefaultsKey(keyName)];
    return KDSuccess();
  }
}

- (void)createKey:(NSString *)keyName
            title:(NSString *)title
         subtitle:(NSString *)subtitle
    fallbackLabel:(NSString *)fallbackLabel
      cancelLabel:(NSString *)cancelLabel
       completion:(void (^)(KDBiometricsOutcome *))completion
{
  LAContext *context = KDMakeContext(fallbackLabel, cancelLabel, NO);
  NSError *error = nil;
  if (![context canEvaluatePolicy:KDBiometricPolicy error:&error]) {
    if (error.code == LAErrorBiometryLockout) {
      completion(KDFailure(@"lockout", error.localizedDescription));
    } else {
      completion(KDFailure(@"unavailable", error.localizedDescription));
    }
    return;
  }
  if (![self beginPrompt:context keyName:keyName]) {
    completion(KDFailure(@"busy", @"Another biometric prompt is already in progress"));
    return;
  }
  NSUInteger generation = [self generationFor:keyName];
  __weak KDBiometrics *weakSelf = self;
  [context evaluatePolicy:KDBiometricPolicy
          localizedReason:KDLocalizedReason(title, subtitle)
                    reply:^(BOOL success, NSError *_Nullable evaluateError) {
                      KDBiometrics *strongSelf = weakSelf;
                      [strongSelf endPrompt:context];
                      if (!success) {
                        completion(KDFailureFromError(evaluateError));
                        return;
                      }
                      NSData *state = KDDomainState(context);
                      if (state == nil) {
                        completion(KDFailure(@"error", @"Biometric enrollment state is unavailable"));
                        return;
                      }
                      if (strongSelf == nil) {
                        completion(KDFailure(@"cancelled", @"The plugin was released"));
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
                   completion:(void (^)(KDBiometricsOutcome *))completion
{
  BOOL keyBound = keyName.length > 0;
  NSData *stored = nil;
  if (keyBound) {
    if (!KDEnabledFlag(keyName)) {
      completion(KDFailure(@"keyMissing", @"No enrollment key with this name"));
      return;
    }
    OSStatus status = errSecSuccess;
    stored = KDReadStoredState(keyName, &status);
    if (stored == nil) {
      if (status == errSecInteractionNotAllowed) {
        completion(KDFailure(@"error", @"The keychain is not accessible right now"));
      } else {
        KDClearKeyState(keyName);
        completion(KDFailure(@"invalidated", @"The stored biometric enrollment state is missing"));
      }
      return;
    }
  }
  BOOL useCredential = allowDeviceCredential && !keyBound;
  LAPolicy policy = useCredential ? LAPolicyDeviceOwnerAuthentication : KDBiometricPolicy;
  LAContext *context = KDMakeContext(fallbackLabel, cancelLabel, useCredential);
  NSError *error = nil;
  if (![context canEvaluatePolicy:policy error:&error]) {
    if (error.code == LAErrorBiometryLockout) {
      completion(KDFailure(@"lockout", error.localizedDescription));
    } else if (keyBound && error.code == LAErrorBiometryNotEnrolled) {
      KDClearKeyState(keyName);
      completion(KDFailure(@"invalidated", @"Biometric enrollment changed"));
    } else {
      completion(KDFailure(@"unavailable", error.localizedDescription));
    }
    return;
  }
  if (keyBound) {
    NSData *current = KDDomainState(context);
    if (current != nil && ![current isEqualToData:stored]) {
      KDClearKeyState(keyName);
      completion(KDFailure(@"invalidated", @"Biometric enrollment changed"));
      return;
    }
  }
  if (![self beginPrompt:context keyName:keyBound ? keyName : nil]) {
    completion(KDFailure(@"busy", @"Another biometric prompt is already in progress"));
    return;
  }
  __weak KDBiometrics *weakSelf = self;
  [context evaluatePolicy:policy
          localizedReason:KDLocalizedReason(title, subtitle)
                    reply:^(BOOL success, NSError *_Nullable evaluateError) {
                      [weakSelf endPrompt:context];
                      if (!success) {
                        completion(KDFailureFromError(evaluateError));
                        return;
                      }
                      if (keyBound) {
                        NSData *after = KDDomainState(context);
                        if (after == nil || ![after isEqualToData:stored]) {
                          KDClearKeyState(keyName);
                          completion(KDFailure(@"invalidated", @"Biometric enrollment changed"));
                          return;
                        }
                      }
                      completion(KDSuccess());
                    }];
}

@end

extern "C" {

void KDBiometrics_GetAvailability(int requestId, KDBiometricsAvailabilityCallback callback)
{
  @try {
    NSDictionary *availability = [[KDBiometrics shared] availability];
    KDDeliverAvailability(callback, requestId, [availability[@"available"] boolValue], availability[@"biometryType"],
                          availability[@"reason"]);
  } @catch (NSException *exception) {
    KDDeliverAvailability(callback, requestId, NO, @"none", @"unknown");
  }
}

void KDBiometrics_Authenticate(int requestId, const char *title, const char *subtitle, const char *fallbackLabel,
                               const char *cancelLabel, int allowDeviceCredential, const char *enrollmentKey,
                               KDBiometricsResultCallback callback)
{
  @try {
    [[KDBiometrics shared] authenticateWithTitle:KDString(title)
                                        subtitle:KDString(subtitle)
                                   fallbackLabel:KDString(fallbackLabel)
                                     cancelLabel:KDString(cancelLabel)
                           allowDeviceCredential:allowDeviceCredential != 0
                                   enrollmentKey:KDString(enrollmentKey)
                                      completion:^(KDBiometricsOutcome *outcome) {
                                        KDDeliverResult(callback, requestId, outcome);
                                      }];
  } @catch (NSException *exception) {
    KDDeliverResult(callback, requestId, KDFailure(@"error", exception.reason));
  }
}

void KDBiometrics_CreateEnrollmentKey(int requestId, const char *keyName, const char *title, const char *subtitle,
                                      const char *fallbackLabel, const char *cancelLabel,
                                      KDBiometricsResultCallback callback)
{
  @try {
    NSString *name = KDString(keyName);
    if (!KDIsValidKeyName(name)) {
      KDDeliverResult(callback, requestId,
                      KDFailure(@"error", @"Key name must be 1-128 characters of A-Z, a-z, 0-9, '.', '_' or '-'"));
      return;
    }
    [[KDBiometrics shared] createKey:name
                               title:KDString(title)
                            subtitle:KDString(subtitle)
                       fallbackLabel:KDString(fallbackLabel)
                         cancelLabel:KDString(cancelLabel)
                          completion:^(KDBiometricsOutcome *outcome) {
                            KDDeliverResult(callback, requestId, outcome);
                          }];
  } @catch (NSException *exception) {
    KDDeliverResult(callback, requestId, KDFailure(@"error", exception.reason));
  }
}

void KDBiometrics_GetEnrollmentKeyStatus(int requestId, const char *keyName, KDBiometricsStatusCallback callback)
{
  @try {
    NSString *name = KDString(keyName);
    if (!KDIsValidKeyName(name)) {
      KDDeliverStatus(callback, requestId, @"unavailable");
      return;
    }
    KDDeliverStatus(callback, requestId, [[KDBiometrics shared] statusFor:name]);
  } @catch (NSException *exception) {
    KDDeliverStatus(callback, requestId, @"unavailable");
  }
}

void KDBiometrics_DeleteEnrollmentKey(int requestId, const char *keyName, KDBiometricsStatusCallback callback)
{
  @try {
    NSString *name = KDString(keyName);
    if (KDIsValidKeyName(name)) {
      [[KDBiometrics shared] deleteKey:name];
    }
  } @catch (NSException *exception) {
  }
  KDDeliverStatus(callback, requestId, @"deleted");
}

void KDBiometrics_Cancel(void)
{
  @try {
    [[KDBiometrics shared] cancel];
  } @catch (NSException *exception) {
  }
}

}
