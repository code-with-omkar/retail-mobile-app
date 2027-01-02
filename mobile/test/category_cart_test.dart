import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/app.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/riverpod_config.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/session_store.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/auth_fakes.dart';

void main() {
  testWidgets('a category page offers the way to the cart once something is added', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final sp = await SharedPreferences.getInstance();
    tester.view.physicalSize = const Size(390, 844) * 3;
    tester.view.devicePixelRatio = 3;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(ProviderScope(retry: noAutomaticRetry, overrides: [sharedPrefsProvider.overrideWithValue(sp), sessionStoreProvider.overrideWithValue(MemorySessionStore()), authRepositoryProvider.overrideWithValue(AuthHarness().repo), appConfigProvider.overrideWithValue(const AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://test.invalid', useSeedData: true))], child: const QuickCartApp()));
    await tester.pumpAndSettle();

    await tester.scrollUntilVisible(find.text('Shop by category'), 300, scrollable: find.byType(Scrollable).first);
    await tester.drag(find.byType(CustomScrollView).first, const Offset(0, -200));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Veggies').last);
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('cart-strip')), findsNothing);

    await tester.tap(find.bySemanticsLabel(RegExp(r'^Add ')).first);
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('cart-strip')), findsOneWidget);

    await tester.tap(find.byKey(const Key('cart-strip')));
    await tester.pumpAndSettle();
    expect(find.textContaining('cart', findRichText: true), findsWidgets);
  });
}
