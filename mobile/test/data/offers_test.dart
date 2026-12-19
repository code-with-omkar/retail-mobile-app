import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/app.dart';
import 'package:quickcart_customer/core/widgets.dart';
import 'package:quickcart_customer/features/offers/offer_products.dart';
import 'package:quickcart_customer/features/offers/offers_widgets.dart';
import 'package:quickcart_customer/features/offers/sale_countdown.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/riverpod_config.dart';
import 'package:quickcart_customer/data/api/api_client.dart';
import 'package:quickcart_customer/data/dto/auth_dto.dart';
import 'package:quickcart_customer/data/dto/catalog_dto.dart';
import 'package:quickcart_customer/data/dto/order_dto.dart';
import 'package:quickcart_customer/data/models.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/repositories/catalog_repository.dart';
import 'package:quickcart_customer/data/repositories/offers_repository.dart';
import 'package:quickcart_customer/data/repositories/product_store.dart';
import 'package:quickcart_customer/data/seed.dart' as seed;
import 'package:quickcart_customer/features/auth/auth_controller.dart';
import 'package:quickcart_customer/features/offers/auto_rail.dart';
import 'package:quickcart_customer/features/offers/festival_card.dart';
import 'package:quickcart_customer/features/offers/offers_controller.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../support/commerce_fakes.dart';
import '../support/fake_adapter.dart';

class _Auth extends AuthNotifier {
  @override
  AuthState build() => const AuthState(AuthStatus.signedIn, CustomerProfile(id: 'u1', fullName: 'Asha Patil', email: 'asha@example.test'));
}

class _Offers implements OffersRepository {
  _Offers({this.active_ = const [], this.recent = const [], this.single, this.bought = const []});
  final List<CatalogProductDto> bought;
  final List<Offer> active_;
  final List<RecentStore> recent;
  final Offer? single;
  final asked = <String>[];

  @override
  Future<List<Offer>> active([String? storeId]) async => active_;

  @override
  Future<Offer?> offer(String id) async {
    asked.add(id);
    return single;
  }

  @override
  Future<List<RecentStore>> recentStores() async => recent;

  @override
  Future<List<CatalogProductDto>> boughtBefore(String storeId) async => bought;
}

Future<void> _open(WidgetTester tester, _Offers offers, {FakeNotificationRepository? notes, bool noStore = false, List<Order> orders = const [], List<NearestStore>? stores, Size screen = const Size(390, 2400)}) async {
  SharedPreferences.setMockInitialValues({});
  final sp = await SharedPreferences.getInstance();
  tester.view.physicalSize = screen * 3;
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  final products = ProductStore()..putAll(seed.products);
  await tester.pumpWidget(ProviderScope(retry: noAutomaticRetry, overrides: [
    sharedPrefsProvider.overrideWithValue(sp),
    appConfigProvider.overrideWithValue(const AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://test.invalid')),
    authProvider.overrideWith(_Auth.new),
    cartRepositoryProvider.overrideWithValue(FakeCartRepository()),
    orderRepositoryProvider.overrideWithValue(FakeOrderRepository()..orders.addAll(orders)),
    offersRepositoryProvider.overrideWithValue(offers),
    if (notes != null) notificationRepositoryProvider.overrideWithValue(notes),
    productStoreProvider.overrideWithValue(products),
    selectedStoreProvider.overrideWith((ref) async => noStore ? null : _store),
    serviceableStoresProvider.overrideWith((ref) async => stores ?? [_store]),
    catalogRepositoryProvider.overrideWithValue(CachingCatalogRepository(const SeedCatalogRepository(), products)),
  ], child: const QuickCartApp()));
  await tester.pumpAndSettle();
}

const _store = NearestStore(id: 's1', name: 'Harbor Point', distanceKm: 2.0, estimatedMinutes: 20);
const _discount = Offer(id: 'o1', title: 'Tomato week', body: 'Fresh tomatoes for less.', discountPercent: 20, productIds: ['p1']);

void main() {
  group('the repository', () {
    late FakeAdapter adapter;
    late ApiOffersRepository repo;
    setUp(() {
      adapter = FakeAdapter();
      repo = ApiOffersRepository(ApiClient(config: const AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://api.test'), dio: Dio()..httpClientAdapter = adapter));
    });

    test('active offers are read for the store and the picture becomes a full link', () async {
      adapter.replyJson({
        'success': true,
        'data': [
          {'id': 'o1', 'titleEn': 'Tomato week', 'bodyEn': 'Less', 'titleMr': 'टोमॅटो', 'imageUrl': '/media/offers/a.png', 'discountPercent': 20, 'endsAt': '2026-10-20T10:00:00Z', 'productIds': ['p1'], 'showOnLoad': true}
        ]
      });

      final offers = await repo.active('s1');

      expect(adapter.requests.single.path, '/api/catalog/offers');
      expect(adapter.requests.single.queryParameters['storeId'], 's1');
      final offer = offers.single;
      expect((offer.title, offer.imageUrl, offer.discountPercent, offer.showOnLoad), ('Tomato week', 'http://api.test/media/offers/a.png', 20, true));
      expect(offer.productIds, ['p1']);
      expect(offer.titleIn(true), 'टोमॅटो');
      expect(offer.titleIn(false), 'Tomato week');
      expect(offer.bodyIn(true), 'Less');
    });

    test('an offer that is gone is null, and a found one lists its stores', () async {
      adapter.replyJson({
        'success': true,
        'data': {
          'id': 'o1',
          'titleEn': 'x',
          'running': false,
          'stores': [
            {'id': 's1', 'name': 'Harbor'}
          ],
          'productIds': []
        }
      });
      final found = await repo.offer('o1');
      expect((found!.running, found.stores.single.name), (false, 'Harbor'));

      adapter.replyJson({'success': false, 'message': 'Offer not found.'}, status: 404);
      expect(await repo.offer('nope'), isNull);
    });

    test('recent stores come newest first as the API sends them', () async {
      adapter.replyJson({
        'success': true,
        'data': [
          {'id': 's1', 'name': 'Harbor', 'address': 'Pier 1', 'lastOrderedAt': '2026-10-14T10:00:00Z'}
        ]
      });

      final stores = await repo.recentStores();

      expect(adapter.requests.single.path, '/api/customer/recent-stores');
      expect((stores.single.name, stores.single.address), ('Harbor', 'Pier 1'));
    });

    test('a notification carries its offer and picture', () {
      final note = notificationFromJson({'id': 'n1', 'type': 'Offer', 'title': 't', 'message': 'm', 'isRead': false, 'createdAt': '2026-10-14T10:00:00Z', 'category': 'Offer', 'campaignId': 'o1', 'imageUrl': '/media/offers/a.png'});

      expect((note.campaignId, note.imageUrl), ('o1', '/media/offers/a.png'));
      expect(note.asRead().campaignId, 'o1');
    });
  });

  group('on Home', () {
    testWidgets('offers show on Home with no store chosen', (tester) async {
      await _open(tester, _Offers(active_: const [_discount], single: _discount), noStore: true);

      expect(find.text('Offers for you'), findsOneWidget);
      expect(find.text('Tomato week'), findsOneWidget);
    });

    testWidgets('an offer one store made says which store, and one for the whole business says nothing', (tester) async {
      const fromStore = Offer(id: 'o7', title: 'Store week', discountPercent: 10, stores: [OfferStore('s1', 'Harbor Point')]);
      await _open(tester, _Offers(active_: const [fromStore, _discount], single: _discount), noStore: true);

      expect(find.text('From Harbor Point'), findsOneWidget);
      expect(find.textContaining('From '), findsOneWidget);
    });

    testWidgets('a running offer is a banner, and tapping it opens the offer', (tester) async {
      final offers = _Offers(active_: const [_discount], single: _discount);
      await _open(tester, offers);

      expect(find.text('Offers for you'), findsOneWidget);
      expect(find.text('Tomato week'), findsOneWidget);
      expect(find.text('20% off'), findsOneWidget);

      await tester.tap(find.text('Tomato week'));
      await tester.pumpAndSettle();

      expect(offers.asked, ['o1']);
      expect(find.text('Fresh tomatoes for less.'), findsOneWidget);
      expect(find.text('Products in this offer'), findsOneWidget);
    });

    testWidgets('an offer with a festival design is its festival card in the row, a plain one is the usual banner, and the card opens the offer', (tester) async {
      const festive = Offer(id: 'o2', title: 'Sweets sale', titleMr: 'मिठाई सेल', cardDesign: 'diwali', discountPercent: 15, body: 'Mithai for less.');
      final offers = _Offers(active_: const [festive, _discount], single: festive);
      await _open(tester, offers);

      expect(find.byType(FestivalCard), findsOneWidget); // only the festive one
      expect(find.text('Sweets sale'), findsOneWidget);
      expect(find.text('Shop Diwali'), findsOneWidget);
      expect(find.text('Tomato week'), findsOneWidget); // the plain banner is still there beside it

      await tester.tap(find.byType(FestivalCard));
      await tester.pumpAndSettle();

      expect(offers.asked, ['o2']);
      expect(find.byType(FestivalCard), findsOneWidget); // the opened offer shows its card at the top
      expect(find.text('Mithai for less.'), findsOneWidget);
    });

    testWidgets('an offer picture with a festival design is the card with the picture behind it, not the built-in artwork', (tester) async {
      const festive = Offer(id: 'o3', title: 'Holi colours', cardDesign: 'holi', imageUrl: 'http://test.invalid/media/offers/h.jpg');
      await _open(tester, _Offers(active_: const [festive]));

      expect(find.byType(FestivalCard), findsOneWidget);
      expect(find.byWidgetPredicate((w) => w is CustomPaint && w.painter is FestivalMotifPainter), findsNothing);
      expect(find.text('Shop Holi'), findsOneWidget);
    });

    testWidgets('a discount shows up to three products under its card, and "See all products" lists every one', (tester) async {
      final ids = [for (final product in seed.products.take(5)) product.id];
      final big = Offer(id: 'o4', title: 'Big week', discountPercent: 10, productIds: ids);
      final offers = _Offers(active_: [big], single: big);
      await _open(tester, offers);

      expect(find.descendant(of: find.byType(OfferBlock), matching: find.byType(ProductCard)), findsNWidgets(3));
      await tester.tap(find.text('See all products'));
      await tester.pumpAndSettle();

      expect(find.byType(OfferProductsScreen), findsOneWidget);
      expect(find.descendant(of: find.byType(OfferProductsScreen), matching: find.byType(ProductCard)), findsNWidgets(5));
      expect(find.text('Big week'), findsOneWidget);
      expect(find.text('10% off'), findsWidgets);
      expect(tester.takeException(), isNull);
    });

    testWidgets('a chosen picture size shapes the card', (tester) async {
      const square = Offer(id: 'o5', title: 'Square', imageUrl: 'http://test.invalid/media/offers/s.jpg', pictureShape: 'square');
      await _open(tester, _Offers(active_: const [square]));

      final size = tester.getSize(find.byType(OfferImage));
      expect(size.height, closeTo(size.width, 1));
    });

    testWidgets('several offers slide on by themselves and come back to the first', (tester) async {
      const first = Offer(id: 'a', title: 'First', imageUrl: 'http://test.invalid/media/offers/a.jpg');
      const second = Offer(id: 'b', title: 'Second', imageUrl: 'http://test.invalid/media/offers/b.jpg');
      await _open(tester, _Offers(active_: const [first, second]));
      final row = find.descendant(of: find.byType(AutoRail), matching: find.byType(Scrollable));
      double at() => tester.state<ScrollableState>(row.first).position.pixels;
      expect(at(), 0);

      await tester.pump(offerSlideEvery);
      await tester.pumpAndSettle();
      expect(at(), greaterThan(0));

      await tester.pump(offerSlideEvery);
      await tester.pumpAndSettle();
      expect(at(), 0);
    });

    testWidgets('the top of Home takes the colour of the offer on show', (tester) async {
      const first = Offer(id: 'a', title: 'First', imageUrl: 'http://test.invalid/media/offers/a.jpg');
      const second = Offer(id: 'b', title: 'Second', imageUrl: 'http://test.invalid/media/offers/b.jpg');
      await _open(tester, _Offers(active_: const [first, second]));
      final header = find.byKey(const ValueKey('offer-header'));
      expect(header, findsOneWidget);
      expect(((tester.widget<DecoratedBox>(header).decoration as BoxDecoration).gradient! as LinearGradient).colors.first, offerBackground(first));
      final front = ProviderScope.containerOf(tester.element(header));
      expect(front.read(frontOfferProvider), 0);

      await tester.pump(offerSlideEvery);
      await tester.pumpAndSettle();
      expect(front.read(frontOfferProvider), 1);
    });

    testWidgets('a swipe by hand ends on an offer and the top of Home follows it', (tester) async {
      const first = Offer(id: 'a', title: 'First', imageUrl: 'http://test.invalid/media/offers/a.jpg', cardColor: Color(0xFF1B5E20));
      const second = Offer(id: 'b', title: 'Second', imageUrl: 'http://test.invalid/media/offers/b.jpg', cardColor: Color(0xFFB71C1C));
      await _open(tester, _Offers(active_: const [first, second]));
      final header = find.byKey(const ValueKey('offer-header'));
      Color top() => ((tester.widget<DecoratedBox>(header).decoration as BoxDecoration).gradient! as LinearGradient).colors.first;
      expect(top(), const Color(0xFF1B5E20));

      // A short swipe that stops part way still ends on the second offer.
      await tester.drag(find.descendant(of: find.byType(AutoRail), matching: find.byType(Scrollable)).first, const Offset(-180, 0));
      await tester.pumpAndSettle();

      final row = find.descendant(of: find.byType(AutoRail), matching: find.byType(Scrollable));
      final position = tester.state<ScrollableState>(row.first).position;
      expect(position.pixels, position.maxScrollExtent);
      expect(top(), const Color(0xFFB71C1C));
    });

    testWidgets('Buy again is its own row under the offers and above the stores, with the last order', (tester) async {
      const first = Offer(id: 'a', title: 'First', imageUrl: 'http://test.invalid/media/offers/a.jpg');
      const second = NearestStore(id: 's2', name: 'Green Basket', distanceKm: 3, estimatedMinutes: 25);
      final bought = [const CatalogProductDto(id: 'p9', name: 'Basmati', description: '', price: 120, mrp: 120, discountPercent: 0, unitOfMeasure: '1 kg', categoryId: 'c1', inStock: true)];
      await _open(tester, _Offers(active_: const [first], bought: bought), orders: [sampleOrder(number: 'ORD-1005', deliveryFee: 0)], stores: [_store, second]);

      double top(String text) => tester.getTopLeft(find.text(text)).dy;
      expect(top('Offers for you'), lessThan(top('Buy again')));
      expect(top('Buy again'), lessThan(top('Stores that deliver to you')));
      expect(find.text('Your last order · 3 items · ₹162'), findsOneWidget);
      expect(find.text('Basmati'), findsOneWidget);
      await tester.tap(find.text('View order'));
      await tester.pumpAndSettle();
      expect(find.byKey(const ValueKey('order-detail-ORD-1005')), findsOneWidget);
    });

    testWidgets('half banners share a row, and a full banner has a row of its own', (tester) async {
      const a = Offer(id: 'a', title: 'Half A', imageUrl: 'http://test.invalid/media/offers/a.jpg', bannerSize: 'half');
      const b = Offer(id: 'b', title: 'Half B', imageUrl: 'http://test.invalid/media/offers/b.jpg', bannerSize: 'half');
      const c = Offer(id: 'c', title: 'Full C', imageUrl: 'http://test.invalid/media/offers/c.jpg');
      await _open(tester, _Offers(active_: const [a, b, c]));

      Finder banner(String title) => find.byWidgetPredicate((w) => w is Semantics && w.properties.label == title);
      Offset at(String title) => tester.getTopLeft(banner(title));
      expect(at('Half A').dy, at('Half B').dy);
      expect(at('Half A').dx, lessThan(at('Half B').dx));
      expect(at('Full C').dy, greaterThan(at('Half A').dy));
      expect(tester.getSize(banner('Half A')).width, lessThan(tester.getSize(banner('Full C')).width));
    });

    testWidgets('a half banner on its own fills the row, and without any half banner the offers swipe as before', (tester) async {
      const a = Offer(id: 'a', title: 'Half A', imageUrl: 'http://test.invalid/media/offers/a.jpg', bannerSize: 'half');
      const c = Offer(id: 'c', title: 'Full C', imageUrl: 'http://test.invalid/media/offers/c.jpg');
      await _open(tester, _Offers(active_: const [a, c]));

      Finder banner(String title) => find.byWidgetPredicate((w) => w is Semantics && w.properties.label == title);
      expect(tester.getSize(banner('Half A')).width, tester.getSize(banner('Full C')).width);
      expect(find.byType(AutoRail), findsNothing);
    });

    testWidgets('with no offers there is no banner row', (tester) async {
      await _open(tester, _Offers());

      expect(find.text('Offers for you'), findsNothing);
    });

    testWidgets('an offer that asked to be shown when the app opens pops up once', (tester) async {
      const popup = Offer(id: 'o2', title: 'Diwali sale', body: 'Sweets in store.', showOnLoad: true);
      final offers = _Offers(active_: const [popup], single: popup);
      await _open(tester, offers);

      expect(find.text('See the offer'), findsOneWidget);
      await tester.tap(find.text('Close'));
      await tester.pumpAndSettle();
      expect(find.text('See the offer'), findsNothing);
    });

    testWidgets('the popup fits a wide, short screen', (tester) async {
      const popup = Offer(id: 'o2', title: 'Diwali sale', body: 'Sweets in store.', showOnLoad: true, imageUrl: 'http://test.invalid/media/offers/s.jpg', pictureShape: 'square');
      final offers = _Offers(active_: const [popup], single: popup);
      await _open(tester, offers, screen: const Size(1000, 600));

      expect(tester.takeException(), isNull);
      final picture = find.descendant(of: find.byType(Dialog), matching: find.byType(OfferImage));
      expect(tester.getSize(picture).height, lessThanOrEqualTo(300));
      expect(tester.getSize(picture).width, lessThanOrEqualTo(480));
      expect(find.text('See the offer'), findsOneWidget);
    });

    testWidgets('Home banners fill a wide screen without growing tall', (tester) async {
      const offer = Offer(id: 'o1', title: 'Diwali sale', imageUrl: 'http://test.invalid/media/offers/s.jpg', pictureShape: 'square');
      await _open(tester, _Offers(active_: const [offer], single: offer), screen: const Size(1000, 600));

      expect(tester.takeException(), isNull);
      // The blurred backdrop and the whole picture over it, both across the row.
      expect(find.byType(OfferImage), findsNWidgets(2));
      final size = tester.getSize(find.byType(OfferImage).first);
      expect(size.width, greaterThan(900));
      expect(size.height, lessThanOrEqualTo(270));
    });

    testWidgets('Home has no separate row of the stores bought from', (tester) async {
      final offers = _Offers(recent: [
        RecentStore(id: 's9', name: 'Old Town Mart', address: 'Lane 4', lastOrderedAt: DateTime(2026, 10, 14)),
      ]);
      await _open(tester, offers);

      expect(find.text('Your stores'), findsNothing);
    });

    testWidgets('a sale that asks for a countdown shows one on Home and on its page', (tester) async {
      final offer = Offer(id: 'o1', title: 'Tomato week', discountPercent: 20, showCountdown: true, endsAt: DateTime.now().add(const Duration(days: 1, hours: 2)));
      await _open(tester, _Offers(active_: [offer], single: offer));
      expect(find.byType(SaleCountdown), findsOneWidget);
      expect(find.text('Sale ends in'), findsOneWidget);
      expect(find.text('1d'), findsOneWidget);

      await tester.tap(find.byType(SaleCountdown));
      await tester.pumpAndSettle();
      expect(find.byType(SaleCountdown), findsOneWidget);
    });

    testWidgets('with two offers the sale-end bar is only under the offer that asked for it', (tester) async {
      final sale = Offer(id: 'o1', title: 'Tomato week', discountPercent: 20, showCountdown: true, endsAt: DateTime.now().add(const Duration(days: 2)));
      final plain = Offer(id: 'o2', title: 'Plain offer', discountPercent: 10, endsAt: DateTime.now().add(const Duration(days: 3)));
      await _open(tester, _Offers(active_: [sale, plain]));

      expect(find.byType(SaleCountdown), findsOneWidget);
      expect(find.descendant(of: find.byType(SaleCountdown), matching: find.text('Tomato week')), findsOneWidget);
    });

    testWidgets('an offer without the countdown, or one that has ended, shows none', (tester) async {
      final plain = Offer(id: 'o1', title: 'Plain', discountPercent: 10, endsAt: DateTime.now().add(const Duration(days: 1)));
      final over = Offer(id: 'o2', title: 'Over', discountPercent: 10, showCountdown: true, endsAt: DateTime.now().subtract(const Duration(minutes: 1)));
      await _open(tester, _Offers(active_: [plain, over]));

      expect(find.text('Sale ends in'), findsNothing);
    });
  });

  testWidgets('an offer that is gone says so', (tester) async {
    final offers = _Offers(active_: const [_discount]);
    await _open(tester, offers);

    await tester.tap(find.text('Tomato week'));
    await tester.pumpAndSettle();

    expect(find.text('This offer is no longer available.'), findsOneWidget);
  });

  testWidgets('tapping an offer notification opens the offer', (tester) async {
    final notes = FakeNotificationRepository()
      ..items.add(AppNotification(id: 'n1', type: 'Offer', title: 'Tomato week', message: 'Fresh tomatoes for less.', isRead: false, createdAt: DateTime.now(), category: 'Offer', campaignId: 'o1'));
    final offers = _Offers(single: _discount);
    await _open(tester, offers, notes: notes);

    await tester.tap(find.byTooltip('Notifications'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Tomato week'));
    await tester.pumpAndSettle();

    expect(offers.asked, ['o1']);
    expect(find.text('Products in this offer'), findsOneWidget);
  });
}
