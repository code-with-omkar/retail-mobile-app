import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/core/crash_reporting.dart';
import 'package:sentry_flutter/sentry_flutter.dart';

void main() {
  test('crash reporting is off until a key is given', () {
    expect(crashReportingOn(''), isFalse);
    expect(crashReportingOn('   '), isFalse);
    expect(crashReportingOn('https://key@example.test/1'), isTrue);
    expect(crashReportingOn(), isFalse); // no --dart-define in tests
  });

  test('without a key the app simply runs, and nothing else starts', () async {
    var ran = false;
    await runWithCrashReporting(() => ran = true, dsn: '');
    expect(ran, isTrue);
  });

  test('an event loses the person, the request and the trail of taps, and keeps the error', () {
    final event = SentryEvent(
      throwable: StateError('boom'),
      user: SentryUser(id: 'u1', email: 'a@b.test', ipAddress: '1.2.3.4'),
      request: SentryRequest(url: 'https://x/orders/1', data: {'phone': '9876543210'}),
      breadcrumbs: [Breadcrumb(message: 'tapped Pay', data: {'phone': '9876543210'})],
      serverName: 'my-phone',
    );

    final scrubbed = scrubCrashEvent(event, Hint())!;

    expect(scrubbed.user, isNull);
    expect(scrubbed.request, isNull);
    expect(scrubbed.breadcrumbs, isEmpty);
    expect(scrubbed.serverName, isNull);
    expect(scrubbed.throwable, isA<StateError>());
  });

  test('error texts lose request values, email addresses and phone numbers, and keep the rest', () {
    expect(
      scrubText('GET https://api.test/api/offers?lat=19.07&phone=9876543210 failed for a.b+c@mail.co.in, call +919876543210 (code 404)'),
      'GET https://api.test/api/offers?[removed] failed for [email], call [number] (code 404)',
    );
    expect(scrubText('Order 30000000-0000-0000-0000-000000000001 of 250.50'), 'Order 30000000-0000-0000-0000-000000000001 of 250.50');
  });

  test('the error and message texts of an event are scrubbed', () {
    final event = SentryEvent(
      exceptions: [SentryException(type: 'StateError', value: 'No account for 9876543210')],
      message: SentryMessage('Sign-in failed for a@b.test'),
    );

    final scrubbed = scrubCrashEvent(event, Hint())!;

    expect(scrubbed.exceptions!.single.value, 'No account for [number]');
    expect(scrubbed.message!.formatted, 'Sign-in failed for [email]');
  });

  test('the test event is off unless asked for', () => expect(crashTestEvent, isFalse));
}
