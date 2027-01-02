import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/data/api/api_exception.dart';
import 'package:quickcart_customer/data/otp_widget_client.dart';
import 'package:quickcart_customer/data/repositories/auth_repository.dart';

import '../support/auth_fakes.dart';

class _Widget implements OtpWidgetClient {
  final calls = <String>[];
  bool refuseCode = false, refuseRetry = false;

  @override
  Future<String> send(OtpWidgetKeys keys, String identifier) async {
    calls.add('send ${keys.widgetId} $identifier');
    return 'request-${calls.length}';
  }

  @override
  Future<void> retry(OtpWidgetKeys keys, String requestId) async {
    calls.add('retry $requestId');
    if (refuseRetry) throw const ServerException('no more');
  }

  @override
  Future<String> verify(OtpWidgetKeys keys, String requestId, String code) async {
    calls.add('verify $requestId $code');
    if (refuseCode) throw const UnauthorizedException('wrong');
    return 'access-token-1';
  }
}

const _options = {
  'success': true,
  'data': {'phone': true, 'google': false, 'widget': {'widgetId': 'w-1', 'tokenAuth': 't-1'}},
};

(AuthHarness, _Widget, AuthRepository) _setUp() {
  final auth = AuthHarness();
  final widget = _Widget();
  return (auth, widget, AuthRepository(auth.api, auth.store, otpWidget: widget));
}

void main() {
  providerReasonTests();

  test('with a widget on the server, the app sends the code itself and gives the server only the access token', () async {
    final (auth, widget, repo) = _setUp();
    auth.adapter
      ..replyJson(_options)
      ..replyJson(sessionBody(refresh: 'r-widget'))
      ..replyJson(profileBody());

    final sent = await repo.requestOtp('9876543210');
    await repo.verifyOtp(phone: '9876543210', code: '123456');

    expect(sent.resendAfterSeconds, 30);
    expect(widget.calls, ['send w-1 919876543210', 'verify request-1 123456']);
    expect(auth.paths, ['GET /api/auth/options', 'POST /api/auth/otp/widget', 'GET /api/customer/profile']);
    expect(auth.adapter.requests[1].data, {'phone': '9876543210', 'accessToken': 'access-token-1'});
    expect(await auth.store.readRefreshToken(), 'r-widget');
  });

  test('asking again for the same number resends, and another number starts afresh', () async {
    final (auth, widget, repo) = _setUp();
    auth.adapter.replyJson(_options);

    await repo.requestOtp('9876543210');
    await repo.requestOtp('9876543210');
    await repo.requestOtp('6000000000');

    expect(widget.calls, ['send w-1 919876543210', 'retry request-1', 'send w-1 916000000000']);
  });

  test('when no more resends are allowed, the next try sends a new code', () async {
    final (auth, widget, repo) = _setUp();
    auth.adapter.replyJson(_options);
    widget.refuseRetry = true;

    await repo.requestOtp('9876543210');
    await expectLater(repo.requestOtp('9876543210'), throwsA(isA<ServerException>()));
    await repo.requestOtp('9876543210');

    expect(widget.calls.last, 'send w-1 919876543210');
  });

  test('a wrong code reaches neither the server nor the session, and can be typed again', () async {
    final (auth, widget, repo) = _setUp();
    auth.adapter.replyJson(_options);
    widget.refuseCode = true;
    await repo.requestOtp('9876543210');

    await expectLater(repo.verifyOtp(phone: '9876543210', code: '000000'), throwsA(isA<UnauthorizedException>()));
    await expectLater(repo.verifyOtp(phone: '9876543210', code: '000001'), throwsA(isA<UnauthorizedException>()));

    expect(widget.calls.where((c) => c.startsWith('verify')).length, 2);
    expect(auth.paths, ['GET /api/auth/options']);
    expect(await auth.store.readRefreshToken(), isNull);
  });

  test('verifying a number for the account uses the signed-in widget route', () async {
    final (auth, _, repo) = _setUp();
    auth.adapter
      ..replyJson(_options)
      ..replyJson({'success': true, 'data': true});

    await repo.requestPhoneVerification('9876543210');
    await repo.verifyPhone(phone: '9876543210', code: '123456');

    expect(auth.paths, ['GET /api/auth/options', 'POST /api/account/phone/otp/widget']);
  });
}

void providerReasonTests() {
  group('the code service\'s own reason', () {
    const wrapped = 'Exception: Error verifying OTP: Exception: Failed to post data: 400, ';

    test('is read from the answer the package puts at the end of its error', () {
      expect(Msg91OtpWidgetClient.providerReason('$wrapped{"type":"error","message":"otp not match","code":"703"}'), 'otp not match');
    });

    test('is empty when the answer is not JSON or has no message', () {
      expect(Msg91OtpWidgetClient.providerReason('${wrapped}Bad Gateway'), isNull);
      expect(Msg91OtpWidgetClient.providerReason('$wrapped{"type":"error"}'), isNull);
      expect(Msg91OtpWidgetClient.providerReason('Exception: connection lost'), isNull);
    });

    test('never keeps digits in a row, and is cut short', () {
      expect(Msg91OtpWidgetClient.providerReason('$wrapped{"message":"no number 919876543210 here"}'), 'no number … here');
      expect(Msg91OtpWidgetClient.providerReason('$wrapped{"message":"${'x' * 300}"}')!.length, 101);
    });
  });
}
