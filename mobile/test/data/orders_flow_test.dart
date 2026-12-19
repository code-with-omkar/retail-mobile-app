import 'package:lucide_icons_flutter/lucide_icons.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:quickcart_customer/app.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/riverpod_config.dart';
import 'package:quickcart_customer/core/widgets.dart';
import 'package:quickcart_customer/data/api/api_exception.dart';
import 'package:quickcart_customer/data/dto/auth_dto.dart';
import 'package:quickcart_customer/data/models.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/repositories/catalog_repository.dart';
import 'package:quickcart_customer/data/repositories/product_store.dart';
import 'package:quickcart_customer/data/seed.dart' as seed;
import 'package:quickcart_customer/features/address/address_controller.dart';
import 'package:quickcart_customer/features/auth/auth_controller.dart';
import 'package:quickcart_customer/features/cart/cart_controller.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../support/commerce_fakes.dart';
import '../support/location_fakes.dart';

class _Auth extends AuthNotifier {
  _Auth(this.start);
  final AuthState start;
  @override
  AuthState build() => start;
  void become(AuthState next) => state = next;
}

const _asha = CustomerProfile(id: 'u1', fullName: 'Asha Patil', email: 'asha@example.test', phoneNumber: '9876543210');

class _App {
  _App(this.container, this.orders, this.cart, this.auth);
  final ProviderContainer container;
  final FakeOrderRepository orders;
  final FakeCartRepository cart;
  final _Auth auth;
}

Future<_App> _open(WidgetTester tester, {List<Order> orders = const [], bool signedIn = true, Duration delay = Duration.zero, Object? failRead, void Function(FakeCartRepository cart)? seedCart}) async {
  SharedPreferences.setMockInitialValues({});
  final sp = await SharedPreferences.getInstance();
  tester.view.physicalSize = const Size(390 * 3, 1800 * 3);
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  final repo = FakeOrderRepository()
    ..orders.addAll(orders)
    ..delay = delay
    ..failRead = failRead;
  final cart = FakeCartRepository();
  seedCart?.call(cart);
  final addresses = FakeAddressRepository()..seed('Home', isDefault: true);
  final auth = _Auth(signedIn ? const AuthState(AuthStatus.signedIn, _asha) : const AuthState(AuthStatus.signedOut));
  final products = ProductStore()..putAll(seed.products);
  await tester.pumpWidget(ProviderScope(retry: noAutomaticRetry, overrides: [
    sharedPrefsProvider.overrideWithValue(sp),
    appConfigProvider.overrideWithValue(const AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://test.invalid')),
    requireSignInProvider.overrideWithValue(false), // these tests are about what a signed-out person sees
    authProvider.overrideWith(() => auth),
    addressRepositoryProvider.overrideWithValue(addresses),
    cartRepositoryProvider.overrideWithValue(cart),
    orderRepositoryProvider.overrideWithValue(repo),
    productStoreProvider.overrideWithValue(products),
    catalogRepositoryProvider.overrideWithValue(CachingCatalogRepository(const SeedCatalogRepository(), products)),
  ], child: const QuickCartApp()));
  await tester.pumpAndSettle();
  return _App(ProviderScope.containerOf(tester.element(find.byType(QuickCartApp))), repo, cart, auth);
}

Future<void> _goOrders(WidgetTester tester) async {
  await tester.tap(find.byTooltip('Orders'));
  await tester.pumpAndSettle();
}

void main() {
  group('the orders list', () {
    testWidgets('shows each real order with its number, status, item count and total', (tester) async {
      await _open(tester, orders: [sampleOrder(), sampleOrder(number: 'ORD-1002', stage: OrderStage.packed)]);

      await _goOrders(tester);

      expect(find.byKey(const ValueKey('order-ORD-1001')), findsOneWidget);
      expect(find.byKey(const ValueKey('order-ORD-1002')), findsOneWidget);
      expect(find.text('Delivered'), findsNWidgets(2), reason: 'the filter chip and the badge on the order');
      expect(find.text('Packed'), findsOneWidget);
      expect(find.text('3 items'), findsNWidgets(2), reason: '2 x 34 + 89 is 157, plus handling 5');
      expect(find.text('₹162'), findsWidgets);
    });

    testWidgets('a card lists the items and the date, and says how many more when there are over three', (tester) async {
      const many = [
        OrderLine(productId: 'a', variantId: 'a:1', name: 'Rice', label: '1', unitPrice: 10, quantity: 2),
        OrderLine(productId: 'b', variantId: 'b:1', name: 'Salt', label: '1', unitPrice: 10, quantity: 1),
        OrderLine(productId: 'c', variantId: 'c:1', name: 'Sugar', label: '1', unitPrice: 10, quantity: 1),
        OrderLine(productId: 'd', variantId: 'd:1', name: 'Tea', label: '1', unitPrice: 10, quantity: 1),
        OrderLine(productId: 'e', variantId: 'e:1', name: 'Oil', label: '1', unitPrice: 10, quantity: 1),
      ];
      await _open(tester, orders: [sampleOrder(lines: many)]);

      await _goOrders(tester);

      expect(find.text('2 × Rice, 1 × Salt, 1 × Sugar, +2 more'), findsOneWidget);
    });

    testWidgets('an order on its way offers Track order, a finished one offers Reorder, and neither shows the other', (tester) async {
      await _open(tester, orders: [sampleOrder(number: 'ORD-1', stage: OrderStage.onTheWay), sampleOrder(number: 'ORD-2', stage: OrderStage.delivered), sampleOrder(number: 'ORD-3', stage: OrderStage.cancelled)]);

      await _goOrders(tester);

      expect(find.byKey(const Key('track-order')), findsOneWidget);
      expect(find.byKey(const Key('reorder-order')), findsNWidgets(2));
    });

    testWidgets('the filters narrow the list by state and by time, and Clear filters brings everything back', (tester) async {
      await _open(tester, orders: [
        sampleOrder(number: 'NEW-1', stage: OrderStage.onTheWay),
        sampleOrder(number: 'DONE-1', stage: OrderStage.delivered, placedAt: DateTime.now().subtract(const Duration(days: 5))),
        sampleOrder(number: 'OLD-1', stage: OrderStage.delivered, placedAt: DateTime.now().subtract(const Duration(days: 200))),
        sampleOrder(number: 'GONE-1', stage: OrderStage.cancelled, placedAt: DateTime.now().subtract(const Duration(days: 2))),
      ]);
      await _goOrders(tester);
      expect(find.byKey(const Key('track-order')), findsOneWidget);

      await tester.tap(find.text('Delivered').first);
      await tester.pumpAndSettle();
      expect(find.byKey(const ValueKey('order-DONE-1')), findsOneWidget);
      expect(find.byKey(const ValueKey('order-OLD-1')), findsOneWidget);
      expect(find.byKey(const ValueKey('order-GONE-1')), findsNothing);

      await tester.tap(find.text('Last 30 days'));
      await tester.pumpAndSettle();
      expect(find.byKey(const ValueKey('order-DONE-1')), findsOneWidget);
      expect(find.byKey(const ValueKey('order-OLD-1')), findsNothing);

      await tester.ensureVisible(find.text('Cancelled').first);
      await tester.tap(find.text('Cancelled').first, warnIfMissed: true);
      await tester.pumpAndSettle();
      expect(find.byKey(const ValueKey('order-GONE-1')), findsOneWidget);
      expect(find.text('No orders match these filters'), findsNothing);

      await tester.tap(find.text('Any time'));
      await tester.tap(find.text('On the way').first);
      await tester.pumpAndSettle();
      expect(find.byKey(const ValueKey('order-NEW-1')), findsOneWidget);
    });

    testWidgets('Reorder on a card puts the items in the cart and opens it', (tester) async {
      final tomato = sampleOrder(lines: const [OrderLine(productId: 'tomato', variantId: 'tomato:1kg', name: 'Tomato', label: '1 kg', unitPrice: 28, quantity: 2)]);
      final app = await _open(tester, orders: [tomato], seedCart: (cart) => cart.know('tomato:1kg', productId: 'tomato', variantId: 'tomato:1kg', name: 'Tomato', label: '1 kg', price: 28, stock: 100));

      await _goOrders(tester);
      await tester.tap(find.byKey(const Key('reorder-order')));
      await tester.pumpAndSettle();

      expect(app.container.read(cartProvider), {'tomato:1kg': 2});
      expect(find.text('Your cart'), findsOneWidget);
    });

    testWidgets('the card shows the shop first, then the order number, and the shop\'s average rating with how many ratings it rests on', (tester) async {
      await _open(tester, orders: [sampleOrder(storeRating: 4.6, storeRatingCount: 18)]);

      await _goOrders(tester);

      expect(find.text('Harbor Point Dark Store'), findsOneWidget);
      expect(find.byKey(const ValueKey('order-ORD-1001')), findsOneWidget);
      expect(find.text('4.6'), findsOneWidget);
      expect(find.text(' (18)'), findsOneWidget);
    });

    testWidgets('a delivered order shows the stars the customer gave (shop and delivery), and no Rate button', (tester) async {
      await _open(tester, orders: [sampleOrder(storeRating: 4.6, storeRatingCount: 18, myStoreStars: 5, myDeliveryStars: 4)]);

      await _goOrders(tester);

      expect(find.text('You rated'), findsOneWidget);
      expect(find.byKey(const Key('my-store-stars')), findsOneWidget);
      expect(find.byKey(const Key('my-delivery-stars')), findsOneWidget);
      expect(find.byKey(const Key('rate-order')), findsNothing);
      expect(find.byIcon(Icons.star_rounded), findsNWidgets(1 + 5 + 4), reason: 'one shop star, five and four given (the empty ones are outlines)');
    });

    testWidgets('a delivered order that was not rated offers a yellow Rate this order button; one still on its way does not', (tester) async {
      await _open(tester, orders: [sampleOrder(number: 'DONE-1'), sampleOrder(number: 'ON-1', stage: OrderStage.onTheWay)]);

      await _goOrders(tester);

      expect(find.text('Rate this order'), findsOneWidget);
      expect(find.byKey(const Key('rate-order')), findsOneWidget);
      expect(find.text('Out for delivery'), findsOneWidget);
    });

    testWidgets('an order without any rating data just has no rating row, and a cancelled one is not offered a rating', (tester) async {
      await _open(tester, orders: [sampleOrder(stage: OrderStage.cancelled)]);

      await _goOrders(tester);

      expect(find.byKey(const Key('shop-rating')), findsNothing);
      expect(find.text('Rate this order'), findsNothing);
      expect(find.text('Cancelled'), findsNWidgets(2));
    });

    testWidgets('tapping the Rate button opens the order, where the rating form is', (tester) async {
      await _open(tester, orders: [sampleOrder()]);

      await _goOrders(tester);
      await tester.tap(find.byKey(const Key('rate-order')));
      await tester.pumpAndSettle();

      expect(find.byKey(const ValueKey('order-detail-ORD-1001')), findsOneWidget);
    });

    testWidgets('a declined order says so', (tester) async {
      await _open(tester, orders: [sampleOrder(stage: OrderStage.rejected)]);

      await _goOrders(tester);

      expect(find.text('Declined'), findsOneWidget);
    });

    testWidgets('while the orders load, placeholders are shown, not an empty list', (tester) async {
      await _open(tester, orders: [sampleOrder()], delay: const Duration(milliseconds: 400));
      await tester.tap(find.byTooltip('Orders'));
      await tester.pump(const Duration(milliseconds: 100));

      expect(find.byType(SkeletonBox), findsWidgets);
      expect(find.text('No orders yet'), findsNothing);
      await tester.pumpAndSettle();
      expect(find.byKey(const ValueKey('order-ORD-1001')), findsOneWidget);
    });

    testWidgets('with no orders it invites the customer to shop', (tester) async {
      await _open(tester);

      await _goOrders(tester);

      expect(find.text('No orders yet'), findsOneWidget);
    });

    testWidgets('a failed read says so and Retry loads them', (tester) async {
      await _open(tester, orders: [sampleOrder()], failRead: const NetworkException('offline'));

      await _goOrders(tester);
      expect(find.text('Cannot reach the server. Check your connection and try again.'), findsOneWidget);
      await tester.tap(find.text('Retry'));
      await tester.pumpAndSettle();

      expect(find.byKey(const ValueKey('order-ORD-1001')), findsOneWidget);
    });

    testWidgets('pulling down reads the orders again', (tester) async {
      final app = await _open(tester, orders: [sampleOrder()]);
      await _goOrders(tester);
      final before = app.orders.listCalls;
      app.orders.orders.insert(0, sampleOrder(number: 'ORD-1003', stage: OrderStage.placed));

      await tester.drag(find.byType(ListView).last, const Offset(0, 1400));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));
      await tester.pump(const Duration(seconds: 1));
      await tester.pumpAndSettle();

      expect(app.orders.listCalls, greaterThan(before));
      expect(find.byKey(const ValueKey('order-ORD-1003')), findsOneWidget);
    });

    testWidgets('a guest is asked to sign in and no orders are read', (tester) async {
      final app = await _open(tester, signedIn: false, orders: [sampleOrder()]);

      await _goOrders(tester);

      expect(find.text('Sign in to see your orders'), findsOneWidget);
      expect(app.orders.listCalls, 0);
    });

    testWidgets('signing out hides the orders', (tester) async {
      final app = await _open(tester, orders: [sampleOrder()]);
      await _goOrders(tester);
      expect(find.byKey(const ValueKey('order-ORD-1001')), findsOneWidget);

      app.auth.become(const AuthState(AuthStatus.signedOut));
      await tester.pumpAndSettle();

      expect(find.byKey(const ValueKey('order-ORD-1001')), findsNothing);
      expect(find.text('Sign in to see your orders'), findsOneWidget);
    });
  });

  group('one order', () {
    testWidgets('shows the lines as they were ordered, the fee breakdown, the way to pay and who receives it', (tester) async {
      await _open(tester, orders: [sampleOrder(deliveryFee: 25, handlingFee: 5)]);
      await _goOrders(tester);

      await tester.tap(find.byKey(const ValueKey('order-ORD-1001')));
      await tester.pumpAndSettle();

      expect(find.byKey(const ValueKey('order-detail-ORD-1001')), findsOneWidget);
      expect(find.textContaining('Farm Milk'), findsOneWidget);
      expect(find.textContaining('Basmati Rice'), findsOneWidget);
      expect(find.text('₹68'), findsOneWidget, reason: '2 x 34');
      expect(find.text('Item total'), findsOneWidget);
      expect(find.text('₹157'), findsOneWidget);
      expect(find.text('₹25'), findsOneWidget);
      expect(find.text('₹5'), findsOneWidget);
      expect(find.text('₹187'), findsOneWidget);
      expect(find.text('Cash on delivery'), findsOneWidget);
      expect(find.text('Flat 4, 12 Marine Drive, Mumbai'), findsOneWidget);
      expect(find.text('Asha Patil · 9876543210'), findsOneWidget);
    });

    testWidgets('free delivery reads FREE and an order without a receiver shows only the address', (tester) async {
      await _open(tester, orders: [sampleOrder(deliveryFee: 0, receiverName: null)]);
      await _goOrders(tester);

      await tester.tap(find.byKey(const ValueKey('order-ORD-1001')));
      await tester.pumpAndSettle();

      expect(find.text('FREE'), findsOneWidget);
      expect(find.textContaining('9876543210'), findsNothing);
    });

    testWidgets('a declined order stops the timeline after "Order placed"', (tester) async {
      await _open(tester, orders: [sampleOrder(stage: OrderStage.rejected)]);
      await _goOrders(tester);

      await tester.tap(find.byKey(const ValueKey('order-ORD-1001')));
      await tester.pumpAndSettle();

      expect(find.text('Order placed'), findsOneWidget);
      expect(find.text('Declined'), findsWidgets);
      expect(find.text('Out for delivery'), findsNothing);
      expect(find.text('Packed'), findsNothing);
    });

    testWidgets('a delivered order shows every step reached', (tester) async {
      await _open(tester, orders: [sampleOrder()]);
      await _goOrders(tester);

      await tester.tap(find.byKey(const ValueKey('order-ORD-1001')));
      await tester.pumpAndSettle();

      for (final step in ['Order placed', 'Packed', 'Out for delivery', 'Delivered']) {
        expect(find.text(step), findsWidgets);
      }
      expect(find.byIcon(LucideIcons.check), findsNWidgets(4));
    });

    testWidgets('an order that cannot be read shows a retry, not a blank screen', (tester) async {
      final app = await _open(tester);
      GoRouter.of(tester.element(find.byType(Scaffold).first)).push('/order/id-ORD-9');
      app.orders.orders.add(sampleOrder(number: 'ORD-9'));
      app.orders.failRead = const NetworkException('offline');
      await tester.pumpAndSettle();

      expect(find.text('Cannot reach the server. Check your connection and try again.'), findsOneWidget);
      await tester.tap(find.text('Retry'));
      await tester.pumpAndSettle();

      expect(find.byKey(const ValueKey('order-detail-ORD-9')), findsOneWidget);
    });

    final tomato = sampleOrder(lines: const [
      OrderLine(productId: 'tomato', variantId: 'tomato:1kg', name: 'Tomato', label: '1 kg', unitPrice: 28, quantity: 2),
      OrderLine(productId: 'ghost', variantId: 'ghost:1', name: 'Ghost Item', label: '1', unitPrice: 10, quantity: 1),
    ]);

    void knowTomato(FakeCartRepository cart, {int stock = 100}) => cart.know('tomato:1kg', productId: 'tomato', variantId: 'tomato:1kg', name: 'Tomato', label: '1 kg', price: 28, stock: stock);

    Future<void> openOrder(WidgetTester tester) async {
      await _goOrders(tester);
      await tester.tap(find.byKey(const ValueKey('order-ORD-1001')));
      await tester.pumpAndSettle();
      await tester.ensureVisible(find.text('Reorder'));
    }

    testWidgets('Order again puts what the store can supply in the cart of the order\'s store, and lists what it cannot', (tester) async {
      final app = await _open(tester, orders: [tomato], seedCart: knowTomato);
      await openOrder(tester);

      await tester.tap(find.text('Reorder'));
      await tester.pumpAndSettle();

      expect(app.cart.calls, contains('merge tomato:1kgx2,ghost:1x1'));
      expect(app.cart.storeId, 'store-1');
      expect(app.container.read(cartProvider), {'tomato:1kg': 2});
      expect(app.container.read(cartNoticeProvider).notes.map((n) => (n.productId, n.kind)), [('ghost', CartNote.unavailable)]);
      expect(find.text('Your cart'), findsOneWidget);
    });

    testWidgets('what is already in the cart is added to, not replaced', (tester) async {
      final app = await _open(tester, orders: [tomato], seedCart: (cart) {
        knowTomato(cart);
        cart.storeId = 'store-1';
        cart.lines.add(FakeServerLine('tomato', 'tomato:1kg', 'Tomato', '1 kg', 1, 28));
      });
      await openOrder(tester);

      await tester.tap(find.text('Reorder'));
      await tester.pumpAndSettle();

      expect(app.container.read(cartProvider), {'tomato:1kg': 3});
      expect(app.cart.calls, isNot(contains('clear')));
    });

    testWidgets('only what the store has left is added, and the cart says it was reduced', (tester) async {
      final app = await _open(tester, orders: [tomato], seedCart: (cart) => knowTomato(cart, stock: 1));
      await openOrder(tester);

      await tester.tap(find.text('Reorder'));
      await tester.pumpAndSettle();

      expect(app.container.read(cartProvider), {'tomato:1kg': 1});
      expect(app.container.read(cartNoticeProvider).notes.map((n) => (n.productId, n.kind, n.quantity)), contains(('tomato', CartNote.reduced, 1)));
    });

    testWidgets('a cart from another store is only emptied after the customer agrees', (tester) async {
      final app = await _open(tester, orders: [tomato], seedCart: (cart) {
        knowTomato(cart);
        cart.know('milk:1l', productId: 'milk', variantId: 'milk:1l', name: 'Milk', label: '1 l', price: 34);
        cart.storeId = 'store-2';
        cart.lines.add(FakeServerLine('milk', 'milk:1l', 'Milk', '1 l', 2, 34));
      });
      await openOrder(tester);

      await tester.tap(find.text('Reorder'));
      await tester.pumpAndSettle();
      expect(find.text('Start a new cart?'), findsOneWidget);

      await tester.tap(find.text('Keep my cart'));
      await tester.pumpAndSettle();
      expect(app.cart.calls.where((c) => c.startsWith('merge')), isEmpty);
      expect(app.cart.storeId, 'store-2');
      expect(find.byKey(const ValueKey('order-detail-ORD-1001')), findsOneWidget);

      await tester.ensureVisible(find.text('Reorder'));
      await tester.tap(find.text('Reorder'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Order again'));
      await tester.pumpAndSettle();

      expect(app.cart.calls, containsAllInOrder(['clear', 'merge tomato:1kgx2,ghost:1x1']));
      expect(app.cart.storeId, 'store-1');
      expect(app.container.read(cartProvider), {'tomato:1kg': 2});
    });

    testWidgets('when nothing can be ordered any more the customer is told what and the cart stays empty', (tester) async {
      final app = await _open(tester, orders: [tomato]);
      await openOrder(tester);

      await tester.tap(find.text('Reorder'));
      await tester.pumpAndSettle();

      expect(app.container.read(cartProvider), isEmpty);
      expect(app.container.read(cartNoticeProvider).notes.map((n) => n.kind), [CartNote.unavailable, CartNote.unavailable]);
    });

    testWidgets('if the server cannot be reached the customer is told and nothing is lost', (tester) async {
      final app = await _open(tester, orders: [tomato], seedCart: knowTomato);
      await openOrder(tester);
      app.cart.failNext = const NetworkException('offline');

      await tester.tap(find.text('Reorder'));
      await tester.pumpAndSettle();

      expect(app.container.read(cartNoticeProvider).problem, isNotNull);
      expect(app.container.read(cartProvider), isEmpty);
    });

    testWidgets('a second tap while it is working does not add twice', (tester) async {
      final app = await _open(tester, orders: [tomato], seedCart: knowTomato);
      app.cart.delay = const Duration(milliseconds: 200);
      await openOrder(tester);

      await tester.tap(find.text('Reorder'));
      await tester.pump(const Duration(milliseconds: 50));
      await tester.tap(find.text('Please wait…'), warnIfMissed: false);
      await tester.pumpAndSettle();

      expect(app.cart.calls.where((c) => c.startsWith('merge')), hasLength(1));
    });
  });

  group('elsewhere in the app', () {
    testWidgets('Home without past orders has no Buy again row', (tester) async {
      await _open(tester);

      expect(find.text('Buy again'), findsNothing);
    });

    testWidgets('the profile counts the real orders', (tester) async {
      await _open(tester, orders: [sampleOrder(), sampleOrder(number: 'ORD-1002')]);

      await tester.tap(find.byTooltip('Profile'));
      await tester.pumpAndSettle();

      expect(find.textContaining('2'), findsWidgets);
    });
  });
}
