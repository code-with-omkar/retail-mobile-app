import 'package:lucide_icons_flutter/lucide_icons.dart';
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import 'core/analytics.dart';
import 'core/l10n.dart';
import 'core/prefs.dart';
import 'core/push.dart';
import 'core/theme.dart';
import 'features/address/address_controller.dart';
import 'features/address/address_editor_screen.dart';
import 'features/address/address_list_screen.dart';
import 'features/address/delivery_actions.dart';
import 'features/auth/auth_controller.dart';
import 'features/favourites/favourites_screen.dart';
import 'features/referral/referral_screen.dart';
import 'features/suggestions/suggestion_screen.dart';
import 'features/auth/auth_screens.dart';
import 'features/auth/auth_widgets.dart';
import 'features/auth/otp_screens.dart';
import 'features/auth/phone_screens.dart';
import 'features/cart/cart_screen.dart';
import 'features/checkout/checkout_screen.dart';
import 'features/dev/api_diagnostics_screen.dart';
import 'core/widgets.dart';
import 'features/home/categories_screen.dart';
import 'features/service/service_gate.dart';
import 'features/home/home_screen.dart';
import 'features/notifications/notifications_controller.dart';
import 'features/notifications/notifications_screen.dart';
import 'features/notifications/push_registration.dart';
import 'features/offers/offer_products.dart';
import 'features/offers/offer_screen.dart';
import 'features/orders/orders_controller.dart';
import 'features/orders/order_detail_screen.dart';
import 'features/orders/orders_screen.dart';
import 'features/payment/pay_screen.dart';
import 'features/product/product_screen.dart';
import 'features/profile/account_screens.dart';
import 'features/profile/profile_screen.dart';
import 'features/shell/app_shell.dart';
import 'data/providers.dart';
import 'features/stores/stores_screen.dart';
import 'features/welcome/welcome_screen.dart';

/// Pages a person who is not signed in can open: the start page and the sign-in and password pages. Everything else needs a sign-in
/// (the API enforces this too), so the app starts on the start page and there is no browsing as a guest.
/// Whether nothing but the start page opens signed out. On in every real build; off for offline demo data, which has no server to sign in to
/// (and in tests of what a signed-out person sees).
final requireSignInProvider = Provider<bool>((ref) => !ref.watch(appConfigProvider).useSeedData);

/// Screens that need a signed-in customer even where guests are allowed (offline demo data). The API enforces this too.
const _signInRequired = ['/checkout', '/account'];

const _signedOutPages = ['/welcome', '/phone', '/otp', '/login', '/register', '/forgot', '/reset', '/dev/api'];

/// [auth] is read at navigation time; [refresh] re-runs the redirect when the sign-in state changes.
/// With [requireSignIn] (every real build) the app starts on the start page and nothing else opens signed out. Offline demo data has no
/// server to sign in to, so there guests browse and only checkout and the account pages ask for a sign-in.
GoRouter createRouter({AuthState Function()? auth, Listenable? refresh, bool requireSignIn = true}) => GoRouter(
      refreshListenable: refresh,
      // A link to a page that does not exist.
      errorBuilder: (context, _) => AppScaffold(
        appBar: appTopBar(context, context.tr('Page not found')),
        body: EmptyState(icon: LucideIcons.searchX, title: context.tr('Page not found'), message: context.tr('This page does not exist or has moved.'), actionLabel: context.tr('Go to home'), onAction: () => context.go('/')),
      ),
      redirect: (_, state) {
        final current = auth?.call();
        // While the stored session is being checked, stay put; the redirect runs again when the answer arrives.
        if (current == null || current.status != AuthStatus.signedOut) return null;
        final path = state.uri.path;
        if (!requireSignIn) return _signInRequired.any((p) => path == p || path.startsWith('$p/')) ? withNext('/welcome', state.uri.toString()) : null;
        if (_signedOutPages.any((p) => path == p || path.startsWith('$p/'))) return null;
        // Opening the app lands on the start page; a link or alert that points inside the app comes back there after signing in.
        return path == '/' ? '/welcome' : withNext('/welcome', state.uri.toString());
      },
      routes: [
        StatefulShellRoute.indexedStack(
          builder: (_, _, shell) => AppShell(shell),
          branches: [
            StatefulShellBranch(routes: [GoRoute(path: '/', builder: (_, _) => const HomeScreen())]),
            StatefulShellBranch(routes: [GoRoute(path: '/categories', builder: (_, _) => const CategoriesScreen())]),
            StatefulShellBranch(routes: [GoRoute(path: '/orders', builder: (_, _) => const OrdersScreen())]),
            StatefulShellBranch(routes: [GoRoute(path: '/profile', builder: (_, _) => const ProfileScreen())]),
          ],
        ),
        if (apiDiagnostics) GoRoute(path: '/dev/api', builder: (_, _) => const ApiDiagnosticsScreen()),
        GoRoute(path: '/stores', builder: (_, _) => const StoresScreen()),
        GoRoute(path: '/cart', builder: (_, _) => const CartScreen()),
        GoRoute(path: '/category/:id', builder: (_, s) => CategoryProductsScreen(s.pathParameters['id']!)),
        GoRoute(path: '/product/:id', builder: (_, s) => ProductScreen(s.pathParameters['id']!)),
        GoRoute(path: '/welcome', builder: (_, s) => WelcomeScreen(next: s.uri.queryParameters['next'])),
        GoRoute(path: '/phone', builder: (_, s) => PhoneScreen(next: s.uri.queryParameters['next'], verify: s.uri.queryParameters['verify'] == '1')),
        GoRoute(
          path: '/otp',
          builder: (_, s) => OtpScreen(s.uri.queryParameters['phone'] ?? '', verify: s.uri.queryParameters['verify'] == '1', next: s.uri.queryParameters['next'], resendSeconds: int.tryParse(s.uri.queryParameters['wait'] ?? '') ?? 30),
        ),
        GoRoute(path: '/login', builder: (_, s) => LoginScreen(next: s.uri.queryParameters['next'])),
        GoRoute(path: '/register', builder: (_, s) => RegisterScreen(next: s.uri.queryParameters['next'])),
        GoRoute(path: '/forgot', builder: (_, _) => const ForgotPasswordScreen()),
        GoRoute(path: '/reset', builder: (_, s) => ResetPasswordScreen(s.uri.queryParameters['email'] ?? '')),
        GoRoute(path: '/account/profile', builder: (_, _) => const EditProfileScreen()),
        GoRoute(path: '/account/password', builder: (_, _) => const ChangePasswordScreen()),
        GoRoute(path: '/account/delete', builder: (_, _) => const DeleteAccountScreen()),
        GoRoute(path: '/address', redirect: (_, _) => '/addresses'),
        GoRoute(path: '/addresses', builder: (_, _) => const AddressListScreen()),
        GoRoute(path: '/favourites', builder: (_, _) => const FavouritesScreen()),
        GoRoute(path: '/refer', builder: (_, _) => const ReferralScreen()),
        GoRoute(path: '/suggest', builder: (_, _) => const SuggestionScreen()),
        GoRoute(path: '/notifications', builder: (_, _) => const NotificationsScreen()),
        GoRoute(path: '/offer/:id', builder: (_, s) => OfferScreen(s.pathParameters['id']!)),
        GoRoute(path: '/offer/:id/products', builder: (_, s) => OfferProductsScreen(s.pathParameters['id']!)),
        GoRoute(path: '/addresses/new', builder: (_, s) => AddressEditorScreen(args: s.extra as AddressEditorArgs?)),
        GoRoute(path: '/addresses/:id/edit', builder: (_, s) => _EditAddressRoute(s.pathParameters['id']!, s.extra as AddressEditorArgs?)),
        GoRoute(path: '/checkout', builder: (_, _) => const CheckoutScreen()),
        GoRoute(path: '/pay/:id', builder: (_, s) => PayScreen(s.pathParameters['id']!, auto: s.uri.queryParameters['auto'] == '1')),
        GoRoute(path: '/order-success/:id', builder: (_, s) => OrderSuccessScreen(s.pathParameters['id']!)),
        GoRoute(path: '/order/:id', builder: (_, s) => OrderDetailScreen(s.pathParameters['id']!)),
      ],
    );

/// The edit screen needs the address. It normally arrives with the navigation; after a restart or a deep link it is looked up here.
class _EditAddressRoute extends ConsumerWidget {
  const _EditAddressRoute(this.id, this.args);
  final String id;
  final AddressEditorArgs? args;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    if (args?.existing != null) return AddressEditorScreen(args: args);
    final saved = ref.watch(savedAddressesProvider);
    final address = saved.value?.where((a) => a.id == id).firstOrNull;
    if (address != null) return AddressEditorScreen(args: AddressEditorArgs(existing: address));
    return const AddressListScreen(); // not found, or still loading: show the list
  }
}

class QuickCartApp extends ConsumerStatefulWidget {
  const QuickCartApp({super.key});

  @override
  ConsumerState<QuickCartApp> createState() => _QuickCartAppState();
}

class _QuickCartAppState extends ConsumerState<QuickCartApp> with WidgetsBindingObserver {
  final _signInChanged = ValueNotifier<int>(0);
  late final _router = createRouter(auth: () => ref.read(authProvider), refresh: _signInChanged, requireSignIn: ref.read(requireSignInProvider));

  final _messenger = GlobalKey<ScaffoldMessengerState>();
  final _push = <StreamSubscription<Object?>>[];

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _listenForPush();
    ref.read(analyticsProvider).track(Track.appOpen);
    ref.listenManual(authProvider, (prev, next) {
      if (prev?.status != next.status) {
        _signInChanged.value++;
        _registerForPush();
      }
    });
    // Messages follow the app's language.
    ref.listenManual(localeProvider, (_, _) => _registerForPush());
  }

  void _registerForPush() {
    if (ref.read(authProvider).isSignedIn) unawaited(ref.read(pushRegistrationProvider).register(ref.read(localeProvider).languageCode));
  }

  void _listenForPush() {
    final client = ref.read(pushClientProvider);
    _push
      ..add(client.arrivals.listen(_showPush))
      ..add(client.taps.listen(_openPush))
      ..add(client.tokenChanges.listen((_) => _registerForPush()));
    unawaited(client.openedBy().then((notice) {
      if (notice != null && mounted) _openPush(notice);
    }));
  }

  void _openPush(PushNotice notice) {
    unawaited(_refreshOrder(notice.orderId));
    _router.push(notice.orderId != null ? '/order/${notice.orderId}' : notice.offerId != null ? '/offer/${notice.offerId}' : '/notifications');
  }

  /// A message about an order means it changed: it is read again at once instead of at the next regular check.
  Future<void> _refreshOrder(String? id) async {
    if (id == null || !ref.read(authProvider).isSignedIn) return;
    try {
      ref.invalidate(trackingProvider(id));
      await ref.read(ordersProvider.notifier).pollOne(id);
    } catch (_) {
      // The regular check tries again.
    }
  }

  Future<void> _showPush(PushNotice notice) async {
    unawaited(ref.read(unreadCountProvider.notifier).poll());
    unawaited(_refreshOrder(notice.orderId));
    if (notice.title.isEmpty && notice.body.isEmpty) return;
    // In the tray like any other notification; on screen only when the phone would not take it.
    if (await ref.read(pushClientProvider).show(notice) || !mounted) return;
    final screen = _router.routerDelegate.navigatorKey.currentContext;
    final text = [notice.title, notice.body].where((part) => part.isNotEmpty).join('\n');
    if (screen == null || !screen.mounted || text.isEmpty) return;
    _messenger.currentState
      ?..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(
        content: Text(text),
        duration: const Duration(seconds: 6),
        persist: false,
        action: SnackBarAction(label: screen.tr('View'), onPressed: () => _openPush(notice)),
      ));
  }

  // Steps still waiting are sent as the app goes to the background, so they are not lost if it is closed there.
  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.paused || state == AppLifecycleState.detached) ref.read(analyticsProvider).flush();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    for (final subscription in _push) {
      subscription.cancel();
    }
    _signInChanged.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp.router(
        title: 'QuickCart',
        debugShowCheckedModeBanner: false,
        theme: QC.theme(Brightness.light),
        darkTheme: QC.theme(Brightness.dark),
        themeMode: ref.watch(themeModeProvider),
        locale: ref.watch(localeProvider),
        supportedLocales: AppStrings.supported,
        localizationsDelegates: const [AppStrings.delegate, GlobalMaterialLocalizations.delegate, GlobalWidgetsLocalizations.delegate, GlobalCupertinoLocalizations.delegate],
        routerConfig: _router,
        scaffoldMessengerKey: _messenger,
        builder: (_, child) => ServiceGate(child: WelcomeGate(onOpenOffer: (id) => _router.push('/offer/$id'), child: child ?? const SizedBox.shrink())),
      );
}
