import 'dart:async';

import 'package:sentry_flutter/sentry_flutter.dart';

/// Crash reporting with Sentry. It is off unless the app is built with `--dart-define=SENTRY_DSN=...`, and it never sends who the person
/// is: no user, no screenshots, and no trail of taps, typing or requests (they can carry phone numbers and addresses).
const crashDsn = String.fromEnvironment('SENTRY_DSN');

/// Which set-up a report came from (`--dart-define=SENTRY_ENVIRONMENT=uat`). Empty leaves Sentry's own choice.
const crashEnvironment = String.fromEnvironment('SENTRY_ENVIRONMENT', defaultValue: String.fromEnvironment('APP_ENV', defaultValue: 'dev'));

/// `--dart-define=SENTRY_TEST_EVENT=true` sends one test error when the app starts, to see that reports arrive. Leave it off otherwise.
const crashTestEvent = bool.fromEnvironment('SENTRY_TEST_EVENT');

const crashTestMessage = 'QuickCart crash reporting test';

/// Error texts can quote what failed: addresses of requests with their values, email addresses, phone numbers.
String scrubText(String text) => text
    .replaceAllMapped(RegExp(r'(https?://[^\s?]*)\?[^\s,)]*'), (m) => '${m[1]}?[removed]')
    .replaceAll(RegExp(r'[\w.+-]+@[\w-]+\.[\w.-]*\w'), '[email]')
    .replaceAll(RegExp(r'(?<![\w-])\+?\d{7,}(?![\w-])'), '[number]');

bool crashReportingOn([String dsn = crashDsn]) => dsn.trim().isNotEmpty;

/// Takes everything that could identify a person out of an event before it leaves the phone. The error and its stack stay.
SentryEvent? scrubCrashEvent(SentryEvent event, Hint hint) {
  event
    ..user = null
    ..request = null
    ..breadcrumbs = const []
    ..serverName = null;
  for (final exception in event.exceptions ?? const <SentryException>[]) {
    final value = exception.value;
    if (value != null) exception.value = scrubText(value);
  }
  final message = event.message;
  if (message != null) event.message = SentryMessage(scrubText(message.formatted));
  return event;
}

/// Runs [app]. With a key it runs inside Sentry (which also catches errors outside the Flutter framework); without one it just runs.
Future<void> runWithCrashReporting(FutureOr<void> Function() app, {String dsn = crashDsn}) async {
  if (!crashReportingOn(dsn)) {
    await app();
    return;
  }
  await SentryFlutter.init((options) {
    options.dsn = dsn.trim();
    options.sendDefaultPii = false;
    options.attachScreenshot = false;
    options.attachViewHierarchy = false;
    options.tracesSampleRate = 0;
    options.beforeSend = scrubCrashEvent;
    options.beforeBreadcrumb = (breadcrumb, hint) => null;
    if (crashEnvironment.isNotEmpty) options.environment = crashEnvironment;
  }, appRunner: () async {
    await app();
    if (crashTestEvent) await Sentry.captureException(StateError(crashTestMessage), stackTrace: StackTrace.current);
  });
}
