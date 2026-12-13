import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:quickcart_customer/app.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/riverpod_config.dart';
import 'package:quickcart_customer/data/api/api_exception.dart';
import 'package:quickcart_customer/data/dto/auth_dto.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/repositories/catalog_repository.dart';
import 'package:quickcart_customer/data/repositories/product_store.dart';
import 'package:quickcart_customer/data/repositories/referral_repository.dart';
import 'package:quickcart_customer/data/seed.dart' as seed;
import 'package:quickcart_customer/data/session_store.dart';
import 'package:quickcart_customer/features/auth/auth_controller.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _Repo implements ReferralRepository {
  _Repo(this.info);
  ReferralInfo info;
  final applied = <String>[];
  Object? failWith;

  @override
  Future<ReferralInfo> mine() async => info;

  @override
  Future<AppliedReferral> apply(String code) async {
    applied.add(code);
    if (failWith != null) throw failWith!;
    info = const ReferralInfo(code: 'QCMINE22', enabled: true, friendAmount: 50, referrerAmount: 75, minOrder: 199, canEnterCode: false, coupons: [
      ReferralCoupon(code: 'RFWELCOME', amount: 50, minOrder: 199, status: 'Available', reason: 'Welcome'),
    ]);
    return const AppliedReferral(couponCode: 'RFWELCOME', amount: 50, minOrder: 199);
  }
}

class _Auth extends AuthNotifier {
  @override
  AuthState build() => const AuthState(AuthStatus.signedIn, CustomerProfile(id: 'u1', fullName: 'Asha Patil', email: 'asha@example.test'));
}

const _on = ReferralInfo(code: 'QCABC234', enabled: true, friendAmount: 50, referrerAmount: 75, minOrder: 199, invited: 3, rewarded: 1, canEnterCode: true);

Future<_Repo> _open(WidgetTester tester, ReferralInfo info) async {
  SharedPreferences.setMockInitialValues({});
  final sp = await SharedPreferences.getInstance();
  tester.view.physicalSize = const Size(390 * 3, 1800 * 3);
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  final repo = _Repo(info);
  final products = ProductStore()..putAll(seed.products);
  await tester.pumpWidget(ProviderScope(retry: noAutomaticRetry, overrides: [
    sharedPrefsProvider.overrideWithValue(sp),
    appConfigProvider.overrideWithValue(const AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://test.invalid')),
    requireSignInProvider.overrideWithValue(false),
    authProvider.overrideWith(_Auth.new),
    sessionStoreProvider.overrideWithValue(MemorySessionStore()),
    referralRepositoryProvider.overrideWithValue(repo),
    productStoreProvider.overrideWithValue(products),
    catalogRepositoryProvider.overrideWithValue(CachingCatalogRepository(const SeedCatalogRepository(), products)),
  ], child: const QuickCartApp()));
  await tester.pumpAndSettle();
  GoRouter.of(tester.element(find.byType(Scaffold).first)).push('/refer');
  await tester.pumpAndSettle();
  return repo;
}

void main() {
  testWidgets('shows the code, what each side gets and how many friends joined', (tester) async {
    await _open(tester, _on);

    expect(find.text('QCABC234'), findsOneWidget);
    expect(find.text('Give ₹50, get ₹75'), findsOneWidget);
    expect(find.textContaining('first order of ₹199 or more'), findsOneWidget);
    expect(find.text('3'), findsOneWidget);
    expect(find.text('Share on WhatsApp'), findsOneWidget);
  });

  testWidgets('entering a friend\'s code gives the coupon and takes the box away', (tester) async {
    final repo = await _open(tester, _on);

    await tester.enterText(find.byKey(const Key('friend-code')), 'QCFRIEND1');
    await tester.tap(find.text('Apply code'));
    await tester.pumpAndSettle();

    expect(repo.applied, ['QCFRIEND1']);
    expect(find.textContaining('Use RFWELCOME on your first order'), findsOneWidget);
    expect(find.byKey(const Key('friend-code')), findsNothing);
    expect(find.text('Your bonus coupons'), findsOneWidget);
  });

  testWidgets('a refused code shows the reason and keeps the box', (tester) async {
    final repo = await _open(tester, _on);
    repo.failWith = const NotFoundException('That code is not valid.', statusCode: 404);

    await tester.enterText(find.byKey(const Key('friend-code')), 'NOPE');
    await tester.tap(find.text('Apply code'));
    await tester.pumpAndSettle();

    expect(find.text('That code is not valid.'), findsOneWidget);
    expect(find.byKey(const Key('friend-code')), findsOneWidget);
  });

  testWidgets('someone who cannot enter a code does not see the box, and used coupons are marked', (tester) async {
    await _open(tester, const ReferralInfo(code: 'QCABC234', enabled: true, friendAmount: 50, referrerAmount: 75, coupons: [
      ReferralCoupon(code: 'RFOLD', amount: 75, minOrder: 0, status: 'Used', reason: 'Friend'),
    ]));

    expect(find.byKey(const Key('friend-code')), findsNothing);
    expect(find.text('RFOLD'), findsOneWidget);
    expect(find.text('Used'), findsOneWidget);
    expect(find.textContaining('their first order'), findsOneWidget);
  });

  testWidgets('says so when the administrator has switched referrals off', (tester) async {
    await _open(tester, const ReferralInfo());

    expect(find.text('Referrals are not available right now.'), findsOneWidget);
  });
}
