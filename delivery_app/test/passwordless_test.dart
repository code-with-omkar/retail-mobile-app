import 'package:quickcart_delivery/theme.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_delivery/api.dart';
import 'package:quickcart_delivery/passwordless.dart';

class _Fake implements PasswordlessApi {
  final asked = <String>[];
  final tried = <(String, String)>[];
  @override
  Future<SignInOptions> signInOptions() async => const SignInOptions(phone: true, google: true);
  @override
  Future<String> signInWithGoogle(String idToken) async => 'Ravi';
  @override
  Future<void> requestCode(String phone) async => asked.add(phone);
  @override
  Future<String> signInWithCode(String phone, String code) async {
    tried.add((phone, code));
    if (code != '123456') throw ApiError('Invalid or expired code.');
    return 'Ravi';
  }

  @override
  Future<String> signInWithWidgetToken(String phone, String accessToken) async => 'Ravi';
}

void main() {
  testWidgets('a partner signs in with the code sent to their mobile', (tester) async {
    final api = _Fake();
    var signedIn = false;
    await tester.pumpWidget(MaterialApp(theme: QC.theme(Brightness.light), home: Scaffold(body: PasswordlessButtons(api: api, onSignedIn: () => signedIn = true, google: const GoogleAccounts('')))));
    await tester.pumpAndSettle();
    expect(find.text('Sign in with Google'), findsNothing, reason: 'this build has no Google client id');

    await tester.tap(find.text('Sign in with mobile OTP'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('phone')), '12345');
    await tester.tap(find.text('Send code'));
    await tester.pumpAndSettle();
    expect(api.asked, isEmpty);

    await tester.enterText(find.byKey(const Key('phone')), '9876543210');
    await tester.tap(find.text('Send code'));
    await tester.pumpAndSettle();
    expect(api.asked, ['9876543210']);

    await tester.enterText(find.byKey(const Key('code')), '000000');
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();
    expect(find.text('Invalid or expired code.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('code')), '123456');
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();
    expect(api.tried.last, ('9876543210', '123456'));
    expect(signedIn, isTrue);
  });
}
