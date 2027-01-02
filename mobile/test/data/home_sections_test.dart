import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/app.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/riverpod_config.dart';
import 'package:quickcart_customer/data/dto/auth_dto.dart';
import 'package:quickcart_customer/data/dto/catalog_dto.dart';
import 'package:quickcart_customer/data/models.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/repositories/catalog_repository.dart';
import 'package:quickcart_customer/data/repositories/home_sections_repository.dart';
import 'package:quickcart_customer/data/repositories/offers_repository.dart';
import 'package:quickcart_customer/data/repositories/product_store.dart';
import 'package:quickcart_customer/data/seed.dart' as seed;
import 'package:quickcart_customer/features/auth/auth_controller.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../support/commerce_fakes.dart';

class _Auth extends AuthNotifier {
  @override
  AuthState build() => const AuthState(AuthStatus.signedIn, CustomerProfile(id: 'u1', fullName: 'Asha Patil', email: 'asha@example.test'));
}

class _Offers implements OffersRepository {
  _Offers(this.offer_);
  final Offer? offer_;
  @override
  Future<List<Offer>> active([String? storeId]) async => const [];
  @override
  Future<Offer?> offer(String id) async => offer_;
  @override
  Future<List<RecentStore>> recentStores() async => const [];
  @override
  Future<List<CatalogProductDto>> boughtBefore(String storeId) async => [
    CatalogProductDto(id: 'p9', name: 'Basmati', description: '', price: 120, mrp: 120, discountPercent: 0, unitOfMeasure: '1 kg', categoryId: seed.products.first.categoryId, inStock: true),
  ];
}

const _store = NearestStore(id: 's1', name: 'Harbor Point', distanceKm: 2.0, estimatedMinutes: 20);

Future<void> _open(WidgetTester tester, List<HomeSectionConfig> sections, {Offer? offer}) async {
  SharedPreferences.setMockInitialValues({});
  final sp = await SharedPreferences.getInstance();
  tester.view.physicalSize = const Size(390, 3600) * 3;
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  final products = ProductStore()..putAll(seed.products);
  await tester.pumpWidget(ProviderScope(retry: noAutomaticRetry, overrides: [
    sharedPrefsProvider.overrideWithValue(sp),
    appConfigProvider.overrideWithValue(const AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://test.invalid')),
    authProvider.overrideWith(_Auth.new),
    cartRepositoryProvider.overrideWithValue(FakeCartRepository()),
    orderRepositoryProvider.overrideWithValue(FakeOrderRepository()),
    offersRepositoryProvider.overrideWithValue(_Offers(offer)),
    homeSectionsProvider.overrideWith((ref) async => sections),
    productStoreProvider.overrideWithValue(products),
    selectedStoreProvider.overrideWith((ref) async => _store),
    serviceableStoresProvider.overrideWith((ref) async => [_store]),
    catalogRepositoryProvider.overrideWithValue(CachingCatalogRepository(const SeedCatalogRepository(), products)),
  ], child: const QuickCartApp()));
  await tester.pumpAndSettle();
}

void main() {
  group('the configurable Home sections', () {
    test('a section from the server keeps its colour, size, rows and offer; one it does not know is dropped', () {
      final known = HomeSectionConfig.fromJson({'key': 'SpecialOffer', 'background': '#6A1B9A', 'boxSize': 'large', 'rows': 9, 'campaignId': 'o1', 'campaignTitle': 'Diwali'})!;

      expect((known.key, known.background, known.boxWidth, known.rows, known.offerId, known.offerTitle), (HomeSectionKey.specialOffer, '#6A1B9A', 170.0, 3, 'o1', 'Diwali'));
      expect(HomeSectionConfig.fromJson({'key': 'Mystery'}), isNull);
    });

    testWidgets('they show in the order the admin chose, and a section left out is not shown', (tester) async {
      await _open(tester, const [HomeSectionConfig(key: HomeSectionKey.onlyForYou), HomeSectionConfig(key: HomeSectionKey.buyAgain)]);

      double top(String text) => tester.getTopLeft(find.text(text)).dy;
      expect(top('Only for you'), lessThan(top('Buy again')));
      expect(find.text('Today’s deals'), findsNothing);
    });

    testWidgets('a special offer shows its products with the offer name, in a coloured band with two rows', (tester) async {
      final offer = Offer(id: 'o1', title: 'Diwali sale', productIds: [seed.products[0].id, seed.products[1].id, seed.products[2].id]);
      await _open(tester, const [HomeSectionConfig(key: HomeSectionKey.specialOffer, background: '#6A1B9A', rows: 2, offerId: 'o1', offerTitle: 'Diwali sale')], offer: offer);

      expect(find.text('Special offer'), findsOneWidget);
      expect(find.text('Diwali sale'), findsOneWidget);
      expect(find.text(seed.products[0].name), findsWidgets);
      final band = find.byWidgetPredicate((w) => w is Container && w.decoration is BoxDecoration && (w.decoration! as BoxDecoration).color == const Color(0xFF6A1B9A));
      expect(band, findsOneWidget);
      final grid = find.descendant(of: band, matching: find.byType(GridView));
      expect(tester.getSize(grid).height, 2 * 190 + 12);
    });

    testWidgets('a special offer with nothing in it leaves no gap', (tester) async {
      await _open(tester, const [HomeSectionConfig(key: HomeSectionKey.specialOffer, offerId: 'o1', offerTitle: 'Diwali sale')], offer: const Offer(id: 'o1', title: 'Diwali sale'));

      expect(find.text('Special offer'), findsNothing);
    });
  });
}
