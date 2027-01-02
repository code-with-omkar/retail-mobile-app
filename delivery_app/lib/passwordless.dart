import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:google_sign_in/google_sign_in.dart';
import 'package:sendotp_flutter_sdk/sendotp_flutter_sdk.dart';

import 'api.dart';
import 'theme.dart';

/// Which ways of signing in the server offers besides the password.
class SignInOptions {
  const SignInOptions({this.phone = false, this.google = false, this.widgetId, this.tokenAuth});
  final bool phone, google;

  /// Set when codes are sent and checked by the MSG91 widget instead of by our server.
  final String? widgetId, tokenAuth;

  factory SignInOptions.fromJson(Map<String, dynamic> j) {
    final w = j['widget'] as Map?;
    return SignInOptions(phone: j['phone'] == true, google: j['google'] == true, widgetId: w?['widgetId'] as String?, tokenAuth: w?['tokenAuth'] as String?);
  }
}

/// Signing in by mobile code or Google. Only a partner an administrator registered gets in.
abstract class PasswordlessApi {
  Future<SignInOptions> signInOptions();
  Future<String> signInWithGoogle(String idToken);
  Future<void> requestCode(String phone);
  Future<String> signInWithCode(String phone, String code);
  Future<String> signInWithWidgetToken(String phone, String accessToken);
}

/// Asks the person to pick a Google account and hands back Google's ID token; the server checks it.
class GoogleAccounts {
  const GoogleAccounts([this.serverClientId = const String.fromEnvironment('GOOGLE_SERVER_CLIENT_ID')]);
  final String serverClientId;

  /// False when this build has no Google client id, so no button that cannot work is shown.
  bool get isConfigured => serverClientId.isNotEmpty;

  static Future<void>? _ready;

  /// Null when the person closed the account picker.
  Future<String?> idToken() async {
    await (_ready ??= GoogleSignIn.instance.initialize(serverClientId: serverClientId));
    try {
      return (await GoogleSignIn.instance.authenticate()).authentication.idToken;
    } on GoogleSignInException catch (e) {
      if (e.code == GoogleSignInExceptionCode.canceled || e.code == GoogleSignInExceptionCode.interrupted) return null;
      rethrow;
    }
  }
}

/// Sends and checks codes with the MSG91 widget. Nothing it returns is logged.
class CodeWidget {
  const CodeWidget();

  /// [identifier] is the number with its country code and no "+". Returns the id of the request.
  Future<String> send(SignInOptions keys, String identifier) async => _call(keys, () => OTPWidget.sendOTP({'identifier': identifier}), const ['reqId', 'message']);

  /// Returns the access token that our server turns into a sign-in.
  Future<String> verify(SignInOptions keys, String requestId, String code) async =>
      _call(keys, () => OTPWidget.verifyOTP({'reqId': requestId, 'otp': code}), const ['access-token', 'message']);

  Future<String> _call(SignInOptions keys, Future<Map<String, dynamic>?> Function() action, List<String> names) async {
    OTPWidget.initializeWidget(keys.widgetId!, keys.tokenAuth!);
    Map<String, dynamic>? answer;
    try {
      answer = await action();
    } catch (_) {
      throw ApiError('The code could not be confirmed. Check the code and your network.');
    }
    if (answer != null && answer['type'] == 'success') {
      for (final name in names) {
        final value = answer[name];
        if (value is String && value.trim().isNotEmpty) return value.trim();
      }
    }
    throw ApiError('The code could not be confirmed. Ask for a new code.');
  }
}

/// The buttons under the password form: a code on the mobile, and Google. Nothing shows for what the server or the build cannot do.
class PasswordlessButtons extends StatefulWidget {
  const PasswordlessButtons({super.key, required this.api, required this.onSignedIn, this.google = const GoogleAccounts(), this.widget = const CodeWidget()});
  final PasswordlessApi api;
  final VoidCallback onSignedIn;
  final GoogleAccounts google;
  final CodeWidget widget;

  @override
  State<PasswordlessButtons> createState() => _PasswordlessButtonsState();
}

class _PasswordlessButtonsState extends State<PasswordlessButtons> {
  SignInOptions _options = const SignInOptions();
  String? _error;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    widget.api.signInOptions().then((o) {
      if (mounted) setState(() => _options = o);
    }).catchError((_) {});
  }

  Future<void> _google() async {
    if (_busy) return;
    setState(() { _busy = true; _error = null; });
    try {
      final token = await widget.google.idToken();
      if (token != null) {
        await widget.api.signInWithGoogle(token);
        if (mounted) widget.onSignedIn();
        return;
      }
    } on ApiError catch (e) {
      _error = e.message;
    } catch (_) {
      _error = 'Google sign-in did not work. Use your password or mobile code.';
    }
    if (mounted) setState(() => _busy = false);
  }

  Future<void> _code() async {
    final done = await Navigator.of(context).push<bool>(MaterialPageRoute(builder: (_) => CodeSignInScreen(api: widget.api, options: _options, widget: widget.widget)));
    if (done == true && mounted) widget.onSignedIn();
  }

  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (_options.phone)
          Padding(padding: const EdgeInsets.only(top: 8), child: OutlinedButton.icon(onPressed: _busy ? null : _code, icon: const Icon(Icons.sms_outlined), label: const Text('Sign in with mobile OTP'))),
        if (_options.google && widget.google.isConfigured)
          Padding(padding: const EdgeInsets.only(top: 8), child: OutlinedButton.icon(onPressed: _busy ? null : _google, icon: const Icon(Icons.account_circle_outlined), label: const Text('Sign in with Google'))),
        if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(_error!, style: TextStyle(color: context.pal.error, fontWeight: FontWeight.w700))),
      ]);
}

/// Mobile number, then the code sent to it.
class CodeSignInScreen extends StatefulWidget {
  const CodeSignInScreen({super.key, required this.api, required this.options, this.widget = const CodeWidget()});
  final PasswordlessApi api;
  final SignInOptions options;
  final CodeWidget widget;

  @override
  State<CodeSignInScreen> createState() => _CodeSignInScreenState();
}

class _CodeSignInScreenState extends State<CodeSignInScreen> {
  final _phone = TextEditingController();
  final _code = TextEditingController();
  String? _requestId, _error;
  bool _sent = false, _busy = false;

  Future<void> _run(Future<void> Function() action) async {
    if (_busy) return;
    setState(() { _busy = true; _error = null; });
    try {
      await action();
    } on ApiError catch (e) {
      _error = e.message;
    }
    if (mounted) setState(() => _busy = false);
  }

  Future<void> _send() => _run(() async {
        final digits = _phone.text.replaceAll(RegExp(r'\D'), '');
        if (!RegExp(r'^[6-9]\d{9}$').hasMatch(digits)) throw ApiError('Enter your 10-digit mobile number.');
        if (widget.options.widgetId != null) {
          _requestId = await widget.widget.send(widget.options, '91$digits');
        } else {
          await widget.api.requestCode(digits);
        }
        _sent = true;
      });

  Future<void> _verify() => _run(() async {
        final digits = _phone.text.replaceAll(RegExp(r'\D'), '');
        final code = _code.text.trim();
        if (code.isEmpty) throw ApiError('Enter the code from the message.');
        if (widget.options.widgetId != null) {
          await widget.api.signInWithWidgetToken(digits, await widget.widget.verify(widget.options, _requestId!, code));
        } else {
          await widget.api.signInWithCode(digits, code);
        }
        if (mounted) Navigator.of(context).pop(true);
      });

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Sign in with OTP')),
        body: ListView(padding: const EdgeInsets.all(24), children: [
          TextField(controller: _phone, key: const Key('phone'), enabled: !_sent, keyboardType: TextInputType.phone, maxLength: 10, inputFormatters: [FilteringTextInputFormatter.digitsOnly], decoration: const InputDecoration(labelText: 'Mobile number', prefixText: '+91 ')),
          if (_sent) TextField(controller: _code, key: const Key('code'), keyboardType: TextInputType.number, decoration: const InputDecoration(labelText: 'Code from the message'), onSubmitted: (_) => _verify()),
          if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(_error!, key: const Key('error'), style: TextStyle(color: context.pal.error, fontWeight: FontWeight.w700))),
          const SizedBox(height: 20),
          FilledButton(onPressed: _busy ? null : (_sent ? _verify : _send), child: Text(_busy ? 'Please wait…' : (_sent ? 'Sign in' : 'Send code'))),
          if (_sent) TextButton(onPressed: _busy ? null : () => setState(() { _sent = false; _code.clear(); _error = null; }), child: const Text('Change number or send again')),
        ]),
      );
}
