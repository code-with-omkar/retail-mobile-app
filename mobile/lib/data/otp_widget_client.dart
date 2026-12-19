import 'dart:convert';

import 'package:sendotp_flutter_sdk/sendotp_flutter_sdk.dart';

import 'api/api_exception.dart';

/// The widget's id and client token, as the server hands them out. The account's auth key never reaches the app.
class OtpWidgetKeys {
  const OtpWidgetKeys({required this.widgetId, required this.tokenAuth});
  final String widgetId, tokenAuth;
}

/// Sends and checks text-message codes through the code provider's widget. After the right code it gives an access token,
/// which only our server can turn into a sign-in. Every failure is an [ApiException], so screens treat it like any other call.
abstract interface class OtpWidgetClient {
  /// [identifier] is the number with its country code and no "+". Returns the id of this request.
  Future<String> send(OtpWidgetKeys keys, String identifier);

  Future<void> retry(OtpWidgetKeys keys, String requestId);

  /// Returns the access token. A wrong or expired code is an [UnauthorizedException].
  Future<String> verify(OtpWidgetKeys keys, String requestId, String code);
}

/// The MSG91 OTP widget (package `sendotp_flutter_sdk`). Nothing it returns is logged.
class Msg91OtpWidgetClient implements OtpWidgetClient {
  const Msg91OtpWidgetClient();

  static const _failed = 'The code service could not do this.';

  @override
  Future<String> send(OtpWidgetKeys keys, String identifier) async {
    final answer = await _call(keys, () => OTPWidget.sendOTP({'identifier': identifier}));
    return _text(answer, const ['reqId', 'message']) ?? (throw const ServerException(_failed));
  }

  @override
  Future<void> retry(OtpWidgetKeys keys, String requestId) async {
    await _call(keys, () => OTPWidget.retryOTP({'reqId': requestId}));
  }

  @override
  Future<String> verify(OtpWidgetKeys keys, String requestId, String code) async {
    final answer = await _call(keys, () => OTPWidget.verifyOTP({'reqId': requestId, 'otp': code}), wrongCode: true);
    return _text(answer, const ['access-token', 'message']) ?? (throw const ServerException(_failed));
  }

  static String? _text(Map<String, dynamic> answer, List<String> names) {
    for (final name in names) {
      final value = answer[name];
      if (value is String && value.trim().isNotEmpty) return value.trim();
    }
    return null;
  }

  Future<Map<String, dynamic>> _call(OtpWidgetKeys keys, Future<Map<String, dynamic>?> Function() action, {bool wrongCode = false}) async {
    OTPWidget.initializeWidget(keys.widgetId, keys.tokenAuth);
    final Map<String, dynamic>? answer;
    try {
      answer = await action();
    } catch (error) {
      // The package reports an HTTP refusal and a lost connection the same way; the status in its text tells them apart.
      if (RegExp(r'data: 4\d\d').hasMatch('$error')) throw _refused(wrongCode, providerReason('$error'));
      throw const NetworkException(_failed);
    }
    if (answer == null || answer['type'] != 'success') throw _refused(wrongCode, _clean(answer?['message']));
    return answer;
  }

  static ApiException _refused(bool wrongCode, String? reason) {
    final errors = reason == null ? const <String>[] : ['$providerReasonPrefix$reason'];
    return wrongCode ? UnauthorizedException(_failed, errors: errors) : ServerException(_failed, errors: errors);
  }

  /// MSG91's own short reason ("OTP not match", "OTP expired"...) from the package's error text, which ends with the HTTP
  /// status and the answer's body. Null when there is none. Digits in a row (a code or a number) are never kept.
  static String? providerReason(String error) {
    final body = RegExp(r'data: \d{3}, (.*)$', dotAll: true).firstMatch(error)?.group(1);
    if (body == null) return null;
    try {
      final decoded = jsonDecode(body);
      return decoded is Map ? _clean(decoded['message']) : null;
    } on FormatException {
      return null;
    }
  }

  static String? _clean(Object? text) {
    if (text is! String) return null;
    final clean = text.replaceAll(RegExp(r'[0-9]{4,}'), '…').replaceAll(RegExp(r'\s+'), ' ').trim();
    if (clean.isEmpty) return null;
    return clean.length > 100 ? '${clean.substring(0, 100)}…' : clean;
  }
}

/// Marks an entry of [ApiException.errors] as the code service's own reason, so a screen can tell it from the API's messages.
const providerReasonPrefix = 'MSG91: ';

/// `--dart-define=OTP_SHOW_PROVIDER_REASON=true` adds the code service's own reason under the sign-in code error (for testing
/// with the real service). Off by default: customers see only the translated message.
const otpShowProviderReason = bool.fromEnvironment('OTP_SHOW_PROVIDER_REASON');
