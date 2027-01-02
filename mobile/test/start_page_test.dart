import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/app.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/riverpod_config.dart';
import 'package:quickcart_customer/data/google_sign_in_service.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/repositories/auth_repository.dart';
import 'package:quickcart_customer/data/session_store.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/auth_fakes.dart';

Future<void> _pump(WidgetTester tester, {required bool seed}) async {
  SharedPreferences.setMockInitialValues({});
  final sp = await SharedPreferences.getInstance();
  final auth = AuthHarness();
  tester.view.physicalSize = const Size(390 * 3, 900 * 3);
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(ProviderScope(retry: noAutomaticRetry, overrides: [
    sharedPrefsProvider.overrideWithValue(sp),
    sessionStoreProvider.overrideWithValue(MemorySessionStore()),
    authRepositoryProvider.overrideWithValue(auth.repo),
    signInOptionsProvider.overrideWith((ref) async => const SignInOptions(phone: false)),
    googleSignInServiceProvider.overrideWithValue(_NoGoogle()),
    appConfigProvider.overrideWithValue(AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://test.invalid', useSeedData: seed)),
  ], child: const QuickCartApp()));
  await tester.pumpAndSettle();
}

class _NoGoogle implements GoogleSignInService {
  @override
  bool get isConfigured => false;

  @override
  Future<String?> idToken() async => null;
}

void main() {
  testWidgets('a real build opens on the sign-in page and offers no guest browsing', (tester) async {
    await _pump(tester, seed: false);
    expect(find.text('Log in'), findsWidgets);
    expect(find.text('Create account'), findsOneWidget);
    expect(find.text('Browse as guest'), findsNothing);
    expect(find.text('Popular near you'), findsNothing);
  });

  testWidgets('with offline demo data there is no server to sign in to, so the app opens on Home', (tester) async {
    await _pump(tester, seed: true);
    expect(find.text('Log in'), findsNothing);
  });
}
