import 'package:lucide_icons_flutter/lucide_icons.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/l10n.dart';
import '../../core/language_toggle.dart';
import '../../core/legal.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/providers.dart';
import '../../data/seed.dart';
import 'auth_controller.dart';
import 'auth_widgets.dart';

/// Welcome screen (see docs/design 03/06). Customers continue with their phone number (a text-message code), with Google
/// when this build has a Google client id, or with an email and password.
class WelcomeScreen extends ConsumerWidget {
  const WelcomeScreen({super.key, this.next});
  final String? next;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final p = context.pal;
    final phoneOn = ref.watch(signInOptionsProvider).value?.phone ?? true;
    return AppScaffold(
      body: SafeArea(
        child: LayoutBuilder(
          builder: (context, c) => SingleChildScrollView(
            padding: const EdgeInsets.symmetric(horizontal: QC.gutter),
            child: ConstrainedBox(
              constraints: BoxConstraints(minHeight: c.maxHeight),
              child: IntrinsicHeight(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  const SizedBox(height: 12),
                  Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                    Flexible(child: Row(mainAxisSize: MainAxisSize.min, children: [
                      Container(width: 52, height: 52, decoration: BoxDecoration(color: Pal.yellow, borderRadius: BorderRadius.circular(18)), child: const Icon(LucideIcons.shoppingBasket, color: Pal.ink)),
                      const SizedBox(width: 10),
                      Flexible(child: Text('QuickCart', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: context.pal.onGround, fontSize: 20, fontWeight: FontWeight.w900))),
                    ])),
                    const LanguageToggle(),
                  ]),
                  const SizedBox(height: 20),
                  Container(
                    width: double.infinity,
                    padding: const EdgeInsets.all(24),
                    decoration: BoxDecoration(color: Pal.yellow, borderRadius: BorderRadius.circular(QC.rCard)),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      const Icon(LucideIcons.store, size: 32, color: Pal.ink),
                      const SizedBox(height: 20),
                      Text(context.tr('Your trusted neighbourhood shop, now digital'), style: const TextStyle(color: Pal.ink, fontSize: 22, fontWeight: FontWeight.w900, height: 1.2)),
                    ]),
                  ),
                  const SizedBox(height: 12),
                  Row(children: [
                    Expanded(child: _FeatureTile(p.tiles[0], LucideIcons.timer, context.tr('{n} min delivery', {'n': '$etaMinutes'}))),
                    const SizedBox(width: 12),
                    Expanded(child: _FeatureTile(p.tiles[1], LucideIcons.leaf, context.tr('Fresh & reliable'))),
                  ]),
                  const SizedBox(height: 24),
                  Text(context.tr('Your local shop,\nnow in your hand.'), style: TextStyle(color: context.pal.onGround, fontSize: 34, fontWeight: FontWeight.w900, height: 1.05)),
                  const Spacer(),
                  const SizedBox(height: 24),
                  if (phoneOn)
                    PillButton(context.tr('Continue with phone'), arrow: true, onPressed: () => context.push(withNext('/phone', next)))
                  else
                    PillButton(context.tr('Log in'), arrow: true, onPressed: () => context.push(withNext('/login', next))),
                  _GoogleButton(next),
                  const SizedBox(height: 4),
                  Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                    if (phoneOn) Flexible(child: TextButton(onPressed: () => context.push(withNext('/login', next)), child: Text(context.tr('Log in'), maxLines: 1, overflow: TextOverflow.ellipsis))),
                    Flexible(child: TextButton(onPressed: () => context.push(withNext('/register', next)), child: Text(context.tr('Create account'), maxLines: 1, overflow: TextOverflow.ellipsis))),
                  ]),
                  Center(child: TextButton(onPressed: () => context.go('/'), child: Text(context.tr('Browse as guest'), style: TextStyle(color: context.pal.mutedOnGround)))),
                  const SizedBox(height: 8),
                ]),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// "Continue with Google": signs in, creating the account the first time. Nothing is shown in a build without a Google client id.
class _GoogleButton extends ConsumerStatefulWidget {
  const _GoogleButton(this.next, {this.terms = false});
  final String? next;

  /// Say what is agreed to, where this button creates an account without the form's tick box.
  final bool terms;

  @override
  ConsumerState<_GoogleButton> createState() => _GoogleButtonState();
}

class _GoogleButtonState extends ConsumerState<_GoogleButton> {
  bool _busy = false;
  String? _error;

  Future<void> _google() async {
    if (_busy) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final token = await ref.read(googleSignInServiceProvider).idToken();
      if (token == null) return; // the person closed the account picker
      await ref.read(authProvider.notifier).loginWithGoogle(token);
      if (mounted) context.go(safeNext(widget.next));
    } catch (e) {
      if (kDebugMode) debugPrint('[auth] google sign-in failed: $e');
      if (mounted) setState(() => _error = context.tr('Google sign-in did not work. Please try again.'));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!ref.watch(googleSignInServiceProvider).isConfigured) return const SizedBox.shrink();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SizedBox(height: 12),
        if (_error != null) ErrorBanner(_error!),
        SoftPillButton(context.tr(_busy ? 'Please wait…' : 'Continue with Google'), height: 60, onPressed: _google),
        if (widget.terms)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Text(context.tr('By continuing with Google you agree to the Terms of Service and Privacy Policy'), textAlign: TextAlign.center, style: TextStyle(fontSize: 12, color: context.pal.mutedOnGround)),
          ),
      ],
    );
  }
}

class _FeatureTile extends StatelessWidget {
  const _FeatureTile(this.color, this.icon, this.label);
  final Color color;
  final IconData icon;
  final String label;

  @override
  Widget build(BuildContext context) => Container(
        height: 132,
        padding: const EdgeInsets.all(18),
        decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(QC.rCard)),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(icon, color: Pal.ink, size: 28),
          const Spacer(),
          Text(label, style: const TextStyle(color: Pal.ink, fontWeight: FontWeight.w900, fontSize: 17, height: 1.15)),
        ]),
      );
}

/// Runs [action] for a form screen: one submit at a time, errors shown above the button, never on a disposed screen.
mixin _Submitting<T extends ConsumerStatefulWidget> on ConsumerState<T> {
  bool busy = false;
  String? error;

  Future<void> submit(GlobalKey<FormState> form, Future<void> Function() action, {bool signingIn = false}) async {
    if (busy || !form.currentState!.validate()) return;
    FocusScope.of(context).unfocus();
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await action();
    } catch (e) {
      if (kDebugMode) debugPrint('[auth] submit failed: $e');
      if (mounted) setState(() => error = accountErrorText(context, e, signingIn: signingIn));
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }
}

class LoginScreen extends ConsumerStatefulWidget {
  const LoginScreen({super.key, this.next});
  final String? next;
  @override
  ConsumerState<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends ConsumerState<LoginScreen> with _Submitting {
  final _form = GlobalKey<FormState>();
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _hide = true;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _login() => submit(_form, () async {
        await ref.read(authProvider.notifier).login(_email.text, _password.text);
        if (mounted) context.go(safeNext(widget.next));
      }, signingIn: true);

  @override
  Widget build(BuildContext context) => AuthScaffold(
        title: context.tr('Welcome back'),
        subtitle: context.tr('Log in to see your orders and saved addresses.'),
        children: [
          Form(
            key: _form,
            child: AutofillGroup(
              child: Column(children: [
                AuthField(context.tr('Email'), LucideIcons.mail, controller: _email, enabled: !busy, keyboard: TextInputType.emailAddress, autofillHints: const [AutofillHints.username, AutofillHints.email], textInputAction: TextInputAction.next, validator: (v) => emailField(context, v)),
                AuthField(
                  context.tr('Password'),
                  LucideIcons.lock,
                  controller: _password,
                  enabled: !busy,
                  obscure: _hide,
                  autofillHints: const [AutofillHints.password],
                  textInputAction: TextInputAction.done,
                  validator: (v) => requiredField(context, v),
                  suffix: passwordToggle(context, _hide, () => setState(() => _hide = !_hide)),
                ),
              ]),
            ),
          ),
          Align(alignment: Alignment.centerRight, child: TextButton(onPressed: () => context.push('/forgot'), child: Text(context.tr('Forgot password?')))),
          if (error != null) ErrorBanner(error!),
          PillButton(context.tr(busy ? 'Please wait…' : 'Log in'), arrow: !busy, onPressed: busy ? null : _login),
          _GoogleButton(widget.next),
          const SizedBox(height: 12),
          Row(mainAxisAlignment: MainAxisAlignment.center, children: [
            Flexible(child: Text(context.tr('New here?'), style: TextStyle(color: context.pal.mutedOnGround))),
            TextButton(onPressed: () => context.pushReplacement(withNext('/register', widget.next)), child: Text(context.tr('Create account'))),
          ]),
        ],
      );
}

class RegisterScreen extends ConsumerStatefulWidget {
  const RegisterScreen({super.key, this.next});
  final String? next;
  @override
  ConsumerState<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends ConsumerState<RegisterScreen> with _Submitting {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _phone = TextEditingController();
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _agree = false;
  bool _hide = true;

  @override
  void dispose() {
    _name.dispose();
    _phone.dispose();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _register() => submit(_form, () async {
        await ref.read(authProvider.notifier).register(fullName: _name.text, email: _email.text, password: _password.text, phoneNumber: _phone.text.trim().isEmpty ? null : _phone.text);
        if (mounted) context.go(safeNext(widget.next));
      });

  @override
  Widget build(BuildContext context) => AuthScaffold(
        title: context.tr('Create your account'),
        subtitle: context.tr('Sign up in a few seconds and start shopping.'),
        children: [
          Form(
            key: _form,
            child: AutofillGroup(
              child: Column(children: [
                AuthField(context.tr('Full name'), LucideIcons.user, controller: _name, enabled: !busy, autofillHints: const [AutofillHints.name], capitalization: TextCapitalization.words, textInputAction: TextInputAction.next, validator: (v) => requiredField(context, v)),
                AuthField(context.tr('Email'), LucideIcons.mail, controller: _email, enabled: !busy, keyboard: TextInputType.emailAddress, autofillHints: const [AutofillHints.email], textInputAction: TextInputAction.next, validator: (v) => emailField(context, v)),
                AuthField(context.tr('Mobile number (optional)'), LucideIcons.phone, controller: _phone, enabled: !busy, keyboard: TextInputType.phone, autofillHints: const [AutofillHints.telephoneNumber], formatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9+ ]'))], textInputAction: TextInputAction.next, validator: (v) => optionalPhoneField(context, v)),
                AuthField(
                  context.tr('Password'),
                  LucideIcons.lock,
                  controller: _password,
                  enabled: !busy,
                  obscure: _hide,
                  autofillHints: const [AutofillHints.newPassword],
                  textInputAction: TextInputAction.done,
                  validator: (v) => passwordField(context, v),
                  suffix: passwordToggle(context, _hide, () => setState(() => _hide = !_hide)),
                ),
              ]),
            ),
          ),
          CheckboxListTile(
            contentPadding: EdgeInsets.zero,
            controlAffinity: ListTileControlAffinity.leading,
            value: _agree,
            onChanged: busy ? null : (v) => setState(() => _agree = v ?? false),
            title: Text(context.tr('I agree to the Terms of Service and Privacy Policy'), style: TextStyle(fontSize: 13, color: context.pal.onGround)),
          ),
          const LegalLinks(),
          const SizedBox(height: 8),
          if (error != null) ErrorBanner(error!),
          PillButton(context.tr(busy ? 'Please wait…' : 'Create account'), arrow: !busy, onPressed: (_agree && !busy) ? _register : null),
          _GoogleButton(widget.next, terms: true),
          Row(mainAxisAlignment: MainAxisAlignment.center, children: [
            Flexible(child: Text(context.tr('Already registered?'), style: TextStyle(color: context.pal.mutedOnGround))),
            TextButton(onPressed: () => context.pushReplacement(withNext('/login', widget.next)), child: Text(context.tr('Log in'))),
          ]),
        ],
      );
}

/// Step 1 of a reset: ask for the email, the API mails an 8-character code (decision D20).
class ForgotPasswordScreen extends ConsumerStatefulWidget {
  const ForgotPasswordScreen({super.key});
  @override
  ConsumerState<ForgotPasswordScreen> createState() => _ForgotPasswordScreenState();
}

class _ForgotPasswordScreenState extends ConsumerState<ForgotPasswordScreen> with _Submitting {
  final _form = GlobalKey<FormState>();
  final _email = TextEditingController();

  @override
  void dispose() {
    _email.dispose();
    super.dispose();
  }

  Future<void> _send() => submit(_form, () async {
        final email = _email.text.trim();
        await ref.read(authRepositoryProvider).forgotPassword(email);
        if (mounted) context.pushReplacement(Uri(path: '/reset', queryParameters: {'email': email}).toString());
      });

  @override
  Widget build(BuildContext context) => AuthScaffold(
        title: context.tr('Reset password'),
        subtitle: context.tr('Enter your email and we will send you a reset code.'),
        children: [
          Form(key: _form, child: AuthField(context.tr('Email'), LucideIcons.mail, controller: _email, enabled: !busy, keyboard: TextInputType.emailAddress, autofillHints: const [AutofillHints.email], validator: (v) => emailField(context, v))),
          if (error != null) ErrorBanner(error!),
          PillButton(context.tr(busy ? 'Please wait…' : 'Send reset code'), arrow: !busy, onPressed: busy ? null : _send),
        ],
      );
}

/// Step 2 of a reset: the emailed code and a new password.
class ResetPasswordScreen extends ConsumerStatefulWidget {
  const ResetPasswordScreen(this.email, {super.key});
  final String email;
  @override
  ConsumerState<ResetPasswordScreen> createState() => _ResetPasswordScreenState();
}

class _ResetPasswordScreenState extends ConsumerState<ResetPasswordScreen> with _Submitting {
  final _form = GlobalKey<FormState>();
  final _code = TextEditingController();
  final _password = TextEditingController();
  bool _hide = true;

  @override
  void dispose() {
    _code.dispose();
    _password.dispose();
    super.dispose();
  }

  static String _clean(String v) => v.toUpperCase().replaceAll(RegExp(r'[^A-Z0-9]'), '');

  Future<void> _reset() => submit(_form, () async {
        await ref.read(authRepositoryProvider).resetPassword(email: widget.email, code: _clean(_code.text), newPassword: _password.text);
        if (!mounted) return;
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(context.tr('Password changed. Log in with your new password.'))));
        context.go('/login');
      });

  @override
  Widget build(BuildContext context) => AuthScaffold(
        title: context.tr('Enter your code'),
        subtitle: context.tr('We sent an 8-character code to {email}. It works for 30 minutes.', {'email': widget.email}),
        children: [
          Form(
            key: _form,
            child: Column(children: [
              AuthField(
                context.tr('Reset code'),
                LucideIcons.mapPin,
                controller: _code,
                enabled: !busy,
                capitalization: TextCapitalization.characters,
                formatters: [FilteringTextInputFormatter.allow(RegExp(r'[A-Za-z0-9 -]')), LengthLimitingTextInputFormatter(9)],
                validator: (v) => _clean(v ?? '').length == 8 ? null : context.tr('Enter the 8-character code'),
              ),
              AuthField(
                context.tr('New password'),
                LucideIcons.lock,
                controller: _password,
                enabled: !busy,
                obscure: _hide,
                autofillHints: const [AutofillHints.newPassword],
                validator: (v) => passwordField(context, v),
                suffix: passwordToggle(context, _hide, () => setState(() => _hide = !_hide)),
              ),
            ]),
          ),
          if (error != null) ErrorBanner(error!),
          PillButton(context.tr(busy ? 'Please wait…' : 'Change password'), arrow: !busy, onPressed: busy ? null : _reset),
          Center(child: TextButton(onPressed: busy ? null : () => context.pushReplacement('/forgot'), child: Text(context.tr('Send a new code')))),
        ],
      );
}
