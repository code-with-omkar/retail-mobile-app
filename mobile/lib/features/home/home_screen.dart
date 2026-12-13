import 'package:lucide_icons_flutter/lucide_icons.dart';

import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../animation/looping_animation.dart';
import '../../core/l10n.dart';
import '../../core/analytics.dart';
import '../../core/polling.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/models.dart';
import '../../data/providers.dart';
import '../address/address_controller.dart';
import '../auth/auth_controller.dart';
import '../festival/festival_widgets.dart';
import '../notifications/notifications_controller.dart';
import '../festival/festival.dart';
import '../../data/repositories/ads_repository.dart';
import '../../data/repositories/offers_repository.dart';
import '../ads/ad_banner.dart';
import '../cart/featured_coupons.dart';
import '../offers/auto_rail.dart';
import '../offers/festival_card.dart';
import '../offers/offer_products.dart';
import '../offers/offers_controller.dart';
import '../offers/offers_widgets.dart';
import '../stores/store_widgets.dart';
import 'product_pager.dart';
import '../../core/theme/app_category_gradients.dart';
import '../../core/net_image.dart';

enum _Mode { deals, all }

class HomeScreen extends ConsumerStatefulWidget {
  const HomeScreen({super.key});
  @override
  ConsumerState<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends ConsumerState<HomeScreen> {
  /// Pop-ups wait for each other, and one is only shown while Home is what the customer is looking at.
  Future<void> _popUps = Future.value();

  void _popUp(Future<void> Function() show) {
    _popUps = _popUps.then((_) async {
      if (mounted && (ModalRoute.of(context)?.isCurrent ?? true)) await show();
    }).catchError((Object _) {});
  }

  static const _searchDebounce = Duration(milliseconds: 350);

  final _controller = TextEditingController();
  Timer? _debounce;
  String _search = '';
  _Mode? _mode;
  ProductPager? _pager;

  bool get _searching => _search.trim().isNotEmpty || _mode != null;

  @override
  void dispose() {
    _debounce?.cancel();
    _pager?.dispose();
    _controller.dispose();
    super.dispose();
  }

  /// Replaces the results pager for the current search / mode and loads its first page.
  void _resetPager() {
    _pager?.dispose();
    _pager = null;
    if (!_searching) return;
    final pager = ProductPager(
      ref.read(catalogRepositoryProvider),
      search: _search.trim().isEmpty ? null : _search.trim(),
      storeId: ref.read(storeIdResolverProvider),
    )..addListener(() => mounted ? setState(() {}) : null);
    _pager = pager;
    pager.loadFirst();
  }

  void _onSearchChanged(String value) {
    setState(() => _search = value);
    _debounce?.cancel();
    _debounce = Timer(_searchDebounce, () {
      setState(_resetPager);
      // Only the short, safe term is recorded, never anything that looks like a phone number or an email.
      if (Analytics.safeTerm(value) case final term?)
        ref.read(analyticsProvider).track(Track.search, detail: term);
    });
  }

  void _setMode(_Mode? mode) {
    _debounce?.cancel();
    setState(() {
      _mode = mode;
      _resetPager();
    });
  }

  String _greeting(BuildContext context) {
    final h = DateTime.now().hour;
    final key = h < 12
        ? 'Good morning'
        : (h < 17 ? 'Good afternoon' : 'Good evening');
    final name = firstNameOf(ref.watch(authProvider)) ?? context.tr('friend');
    return '${context.tr(key)}, $name';
  }

  @override
  Widget build(BuildContext context) {
    // Another store means another catalogue: search results start over.
    ref.listen(selectedStoreProvider, (before, after) {
      if (before?.value?.id != after.value?.id && _searching)
        setState(_resetPager);
    });
    // An offer that asked to pop up when the app opens does so once, as soon as the offers are known.
    ref.listen(activeOffersProvider, (before, after) {
      final offers = after.value;
      if (offers != null && offers.any((o) => o.showOnLoad))
        WidgetsBinding.instance.addPostFrameCallback(
          (_) => _popUp(() => showLoadOfferIfAny(context, ref, offers)),
        );
    });
    // So does a coupon, once for each customer.
    ref.listen(featuredCouponsProvider, (before, after) {
      final coupons = after.value;
      if (coupons != null && coupons.any((c) => c.showAsPopup)) {
        WidgetsBinding.instance.addPostFrameCallback((_) => _popUp(() => showCouponPopupIfAny(context, ref, coupons)));
      }
    });
    // The bell is checked every minute while Home is in front (not in the background, not on another tab).
    // The festival of the day (if any) takes over the top of Home; searching puts the plain header back so results have room.
    final hero = _searching ? null : ref.watch(activeFestivalProvider);
    // Otherwise the top of Home takes the colour of the offer at the front of the row.
    final offers = ref.watch(activeOffersProvider).value ?? const <Offer>[];
    final tint = _searching || hero != null || offers.isEmpty ? null : offers[ref.watch(frontOfferProvider).clamp(0, offers.length - 1)];
    return Polling(
      interval: const Duration(seconds: 60),
      active:
          ref.watch(authProvider.select((a) => a.isSignedIn)) &&
          TickerMode.valuesOf(context).enabled,
      onTick: ref.read(unreadCountProvider.notifier).poll,
      child: Stack(
        children: [
          SafeArea(
            top: hero == null && tint == null,
            bottom: false,
            child: CustomScrollView(
              slivers: [
                if (hero != null) ...[
                  SliverToBoxAdapter(
                    child: _FestivalHero(
                      festival: hero,
                      greeting: _greeting(context),
                      search: _searchBar(context, onHero: true),
                      onShop: () => _setMode(_Mode.deals),
                    ),
                  ),
                  // The page's own colour rises over the bottom of the hero as a rounded sheet, as in the design.
                ] else if (tint != null) ...[
                  SliverToBoxAdapter(
                    child: _OfferHeader(
                      background: offerBackground(tint),
                      ink: offerInk(tint),
                      greeting: _greeting(context),
                      search: _searchBar(context, onHero: true),
                    ),
                  ),
                ] else ...[
                  const SliverPadding(
                    padding: EdgeInsets.fromLTRB(QC.gutter, 12, QC.gutter, 0),
                    sliver: SliverToBoxAdapter(child: _Header()),
                  ),
                  SliverPadding(
                    padding: const EdgeInsets.fromLTRB(
                      QC.gutter,
                      12,
                      QC.gutter,
                      12,
                    ),
                    sliver: SliverToBoxAdapter(
                      child: Text(
                        _greeting(context),
                        style: QC.display(
                          26,
                          color: context.pal.onGround,
                          height: 1.1,
                        ),
                      ),
                    ),
                  ),
                ],
                if (hero == null && tint == null)
                  SliverPadding(
                    padding: const EdgeInsets.symmetric(horizontal: QC.gutter),
                    sliver: SliverToBoxAdapter(child: _searchBar(context)),
                  ),
                const SliverPadding(
                  padding: EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 0),
                  sliver: SliverToBoxAdapter(child: StoreBar()),
                ),
                if (_searching) ..._results(context) else ..._browse(context),
              ],
            ),
          ),
          // Falling lights or petals during a festival, over everything and never taking a tap.
          const Positioned.fill(child: FestivalParticles()),
        ],
      ),
    );
  }

  List<Widget> _browse(BuildContext context) {
    final popular = ref.watch(popularProductsProvider);
    return [
      const SliverToBoxAdapter(child: AdBanner(AdPlace.homeTop)),
      const SliverToBoxAdapter(child: OffersRail()),
      // Buy again and the stores each have their own row.
      const SliverToBoxAdapter(child: BoughtBeforeRail()),
      const SliverToBoxAdapter(child: StoresRail()),
      SliverPadding(
        padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 8),
        sliver: SliverToBoxAdapter(
          child: SectionHeader(
            context.tr('Popular near you'),
            subtitle: context.tr('Most searched in your area today'),
          ),
        ),
      ),
      SliverToBoxAdapter(
        child: SizedBox(
          height: 190,
          child: popular.when(
            loading: () => ListView.separated(
              scrollDirection: Axis.horizontal,
              physics: const NeverScrollableScrollPhysics(),
              padding: const EdgeInsets.symmetric(horizontal: QC.gutter),
              itemCount: 3,
              separatorBuilder: (_, _) => const SizedBox(width: 12),
              itemBuilder: (_, _) =>
                  const SkeletonBox(width: 140, height: 190, radius: QC.rCard),
            ),
            error: (e, _) => Padding(
              padding: const EdgeInsets.symmetric(horizontal: QC.gutter),
              child: Align(
                alignment: Alignment.topCenter,
                child: ErrorState(
                  error: e,
                  compact: true,
                  onRetry: () => ref.invalidate(popularProductsProvider),
                ),
              ),
            ),
            data: (items) => items.isEmpty
                ? Center(
                    child: Text(
                      context.tr('Nothing here yet'),
                      style: TextStyle(color: context.pal.mutedOnGround),
                    ),
                  )
                : ListView.separated(
                    scrollDirection: Axis.horizontal,
                    padding: const EdgeInsets.symmetric(horizontal: QC.gutter),
                    itemCount: items.length,
                    separatorBuilder: (_, _) => const SizedBox(width: 12),
                    itemBuilder: (_, i) => SizedBox(
                      width: 140,
                      child: ProductCard(items[i], rank: i + 1),
                    ),
                  ),
          ),
        ),
      ),
      const SliverToBoxAdapter(
        child: AdBanner(
          AdPlace.homeMiddle,
          padding: EdgeInsets.fromLTRB(QC.gutter, 18, QC.gutter, 0),
        ),
      ),
      SliverToBoxAdapter(child: _TodaysDeals(products: ref.watch(todaysDealsProvider).value ?? const <Product>[], onSeeAll: () => _setMode(_Mode.deals))),
      SliverPadding(
        padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 8),
        sliver: SliverToBoxAdapter(
          child: SectionHeader(
            context.tr('Shop by category'),
            action: context.tr('See all'),
            onAction: () => context.go('/categories'),
          ),
        ),
      ),
      const SliverPadding(
        padding: EdgeInsets.symmetric(horizontal: QC.gutter),
        sliver: SliverToBoxAdapter(child: _CategoryRow()),
      ),
      SliverPadding(
        padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 0),
        sliver: SliverToBoxAdapter(
          child: _AllItemsTile(onTap: () => _setMode(_Mode.all)),
        ),
      ),
      const SliverToBoxAdapter(child: AdBanner(AdPlace.homeBottom, padding: EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 0))),
      const SliverToBoxAdapter(child: SizedBox(height: 24)),
    ];
  }

  List<Widget> _results(BuildContext context) {
    final pager = _pager;
    final deals = _mode == _Mode.deals;
    final items = pager == null
        ? const <Product>[]
        : (deals
              ? pager.items.where((p) => p.discountPct > 0).toList()
              : pager.items);
    final title = deals
        ? context.tr('Today’s deals')
        : (_mode == _Mode.all
              ? context.tr('All items')
              : context.tr('{n} results', {'n': '${pager?.totalCount ?? 0}'}));
    return [
      const SliverToBoxAdapter(child: AdBanner(AdPlace.searchTop)),
      SliverPadding(
        padding: const EdgeInsets.fromLTRB(QC.gutter, 24, QC.gutter, 12),
        sliver: SliverToBoxAdapter(
          child: SectionHeader(
            title,
            action: _mode != null ? context.tr('Clear') : null,
            onAction: () => _setMode(null),
          ),
        ),
      ),
      if (pager == null ||
          pager.isInitialLoading ||
          (_debounce?.isActive ?? false))
        SliverPadding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 0, QC.gutter, 24),
          sliver: SliverGrid.builder(
            gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
              crossAxisCount: 3,
              mainAxisSpacing: 12,
              crossAxisSpacing: 8,
              mainAxisExtent: 186,
            ),
            itemCount: 4,
            itemBuilder: (_, _) =>
                const SkeletonBox(height: 186, radius: QC.rCard),
          ),
        )
      else if (pager.error != null && pager.items.isEmpty)
        SliverFillRemaining(
          hasScrollBody: false,
          child: ErrorState(error: pager.error!, onRetry: pager.retry),
        )
      else if (items.isEmpty && !pager.hasMore)
        SliverFillRemaining(
          hasScrollBody: false,
          child: EmptyState(
            icon: LucideIcons.searchX,
            title: context.tr('Nothing found'),
            message: context.tr('Try a different search.'),
          ),
        )
      else ...[
        SliverPadding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 0, QC.gutter, 12),
          sliver: SliverGrid.builder(
            gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
              crossAxisCount: 3,
              mainAxisSpacing: 12,
              crossAxisSpacing: 8,
              mainAxisExtent: 186,
            ),
            itemCount: items.length,
            itemBuilder: (_, i) => ProductCard(items[i]),
          ),
        ),
        SliverPadding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 0, QC.gutter, 24),
          sliver: SliverToBoxAdapter(
            child: pager.error != null
                ? ErrorState(
                    error: pager.error!,
                    compact: true,
                    onRetry: pager.retry,
                  )
                : pager.hasMore
                ? PillButton(
                    pager.loading
                        ? context.tr('Loading…')
                        : context.tr('Load more'),
                    height: 56,
                    onPressed: pager.loading ? null : pager.loadMore,
                  )
                : const SizedBox.shrink(),
          ),
        ),
      ],
      const SliverToBoxAdapter(child: AdBanner(AdPlace.searchBottom, padding: EdgeInsets.fromLTRB(QC.gutter, 0, QC.gutter, 24))),
    ];
  }

  Widget _searchBar(BuildContext context, {bool onHero = false}) {
    // On the festival hero the shared dark palette would make a dark field, so the field is white with ink text there.
    final p = onHero ? Pal.light : context.pal;
    final store = ref.watch(selectedStoreProvider).value;
    return Container(
      height: 48,
      padding: const EdgeInsets.only(left: 14, right: 6),
      decoration: BoxDecoration(
        color: p.card,
        borderRadius: BorderRadius.circular(QC.rField),
      ),
      child: Row(
        children: [
          Icon(LucideIcons.search, color: p.mutedOnCard),
          const SizedBox(width: 12),
          Expanded(
            child: TextField(
              controller: _controller,
              onChanged: _onSearchChanged,
              textInputAction: TextInputAction.search,
              style: TextStyle(color: p.onCard, fontSize: 16),
              decoration: InputDecoration(
                hintText: store == null
                    ? context.tr('Search tomato, milk, atta…')
                    : context.tr('Search in {store}', {'store': store.name}),
                border: InputBorder.none,
                enabledBorder: InputBorder.none,
                focusedBorder: InputBorder.none,
                filled: false,
                contentPadding: EdgeInsets.zero,
              ),
            ),
          ),
          if (_search.isNotEmpty)
            IconButton(
              tooltip: context.tr('Clear search'),
              icon: Icon(LucideIcons.x, color: p.mutedOnCard),
              onPressed: () {
                _controller.clear();
                _onSearchChanged('');
              },
            ),
          Tooltip(
            message: context.tr('Voice search'),
            child: GestureDetector(
              behavior: HitTestBehavior.opaque,
              onTap: () => ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(context.tr('Voice search is coming soon')),
                ),
              ),
              child: SizedBox(
                width: QC.minTap,
                height: QC.minTap,
                child: Center(
                  child: Container(
                    width: 36,
                    height: 36,
                    decoration: const BoxDecoration(
                      color: Pal.yellow,
                      shape: BoxShape.circle,
                    ),
                    child: const Icon(
                      LucideIcons.mic,
                      size: 20,
                      color: Pal.ink,
                    ),
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

/// The top of Home in the colour of the offer on show, fading into the page. It changes colour as the offers move.
class _OfferHeader extends StatelessWidget {
  const _OfferHeader({required this.background, required this.ink, required this.greeting, required this.search});
  final Color background, ink;
  final String greeting;
  final Widget search;

  @override
  Widget build(BuildContext context) {
    final light = ink.computeLuminance() > .4;
    return AnnotatedRegion<SystemUiOverlayStyle>(
      value: light ? SystemUiOverlayStyle.light : SystemUiOverlayStyle.dark,
      child: TweenAnimationBuilder<Color?>(
        tween: ColorTween(end: background),
        duration: const Duration(milliseconds: 450),
        builder: (context, color, child) => DecoratedBox(
          key: const ValueKey('offer-header'),
          decoration: BoxDecoration(
            gradient: LinearGradient(
              begin: Alignment.topCenter,
              end: Alignment.bottomCenter,
              stops: const [0, .7, 1],
              colors: [color!, color, context.pal.gradient.first],
            ),
          ),
          child: child,
        ),
        // The words read their colours from the palette: white on a dark offer colour, dark on a light one.
        child: Theme(
          data: Theme.of(context).copyWith(extensions: [light ? Pal.darkPal : Pal.light]),
          child: Builder(
            builder: (context) => Padding(
              padding: EdgeInsets.fromLTRB(QC.gutter, MediaQuery.paddingOf(context).top + 12, QC.gutter, 22),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const _Header(),
                  const SizedBox(height: 12),
                  Text(greeting, style: QC.display(26, color: ink, height: 1.1)),
                  const SizedBox(height: 12),
                  search,
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// The v4 festival hero: the festival gradient holds the delivery place, the search, the festival name and a yellow "Shop now".
class _FestivalHero extends ConsumerWidget {
  const _FestivalHero({
    required this.festival,
    required this.greeting,
    required this.search,
    required this.onShop,
  });
  final Festival festival;
  final String greeting;
  final Widget search;
  final VoidCallback onShop;

  @override
  Widget build(BuildContext context, WidgetRef ref) => Stack(
    children: [
      _body(context, ref),
      // The page's own colour rises over the bottom of the hero as a rounded sheet, as in the design.
      Positioned(
        left: 0,
        right: 0,
        bottom: -1,
        height: 25,
        child: DecoratedBox(
          decoration: BoxDecoration(color: context.pal.gradient.first, borderRadius: const BorderRadius.vertical(top: Radius.circular(24))),
        ),
      ),
    ],
  );

  Widget _body(BuildContext context, WidgetRef ref) {
    // With an animation (and motion wanted) the top of Home takes the animation's own colour; otherwise the festival's.
    final animation = festivalMotionAllowed(context, ref) ? this.festival.headerAnimation : null;
    final festival = animation?.color == null ? this.festival : this.festival.painted(animation!.color!);
    final on = festival.textColor;
    final theme = themeOfFestival(festival);
    final title = festival.titleIn(context.isMarathi);
    final line = festival.lineIn(context.isMarathi);
    return Semantics(
      container: true,
      label: line == null ? title : '$title. $line',
      child: Container(
        padding: EdgeInsets.fromLTRB(
          QC.gutter,
          MediaQuery.paddingOf(context).top + 12,
          QC.gutter,
          40,
        ),
        decoration: BoxDecoration(
          gradient: LinearGradient(
            colors: [festival.background, Color.lerp(festival.background, Colors.black, .18)!],
            begin: Alignment.topLeft,
            end: Alignment.bottomRight,
          ),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            // The header reads its colours from the palette: white text on a dark festival colour, dark text on a light one.
            Theme(
              data: Theme.of(context).copyWith(extensions: [on.computeLuminance() > .4 ? Pal.darkPal : Pal.light]),
              child: const _Header(),
            ),
            const SizedBox(height: 14),
            search,
            const SizedBox(height: 18),
            if (animation != null) ...[
              AspectRatio(
                aspectRatio: 700 / 352,
                child: LoopingAnimation(
                  animation.url,
                  playing: ref.watch(festivalMotionProvider),
                  fallback: festival.imageUrl == null
                      ? Center(child: SizedBox(width: 120, height: 120, child: CustomPaint(painter: FestivalMotifPainter(theme))))
                      : NetImage(imageUrl: festival.imageUrl!, fit: BoxFit.cover, errorWidget: (_, _, _) => const SizedBox.shrink()),
                ),
              ),
              const SizedBox(height: 14),
            ] else if (festival.imageUrl != null) ...[
              ExcludeSemantics(
                child: ClipRRect(
                  borderRadius: BorderRadius.circular(QC.rCard),
                  child: AspectRatio(
                    aspectRatio: 700 / 352,
                    child: NetImage(imageUrl: festival.imageUrl!, fit: BoxFit.cover, errorWidget: (_, _, _) => ColoredBox(color: festival.background)),
                  ),
                ),
              ),
              const SizedBox(height: 14),
            ],
            Row(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        greeting,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(
                          color: on.withValues(alpha: .85),
                          fontSize: 13,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                      const SizedBox(height: 4),
                      Text(
                        title,
                        style: QC.display(30, color: on, height: 1.05),
                      ),
                      if (line != null) ...[
                        const SizedBox(height: 6),
                        Text(
                          line,
                          style: TextStyle(
                            color: on.withValues(alpha: .88),
                            fontSize: 13,
                            height: 1.3,
                          ),
                        ),
                      ],
                      const SizedBox(height: 12),
                      GestureDetector(
                        onTap: onShop,
                        child: Container(
                          height: 44,
                          padding: const EdgeInsets.symmetric(horizontal: 18),
                          alignment: Alignment.center,
                          decoration: BoxDecoration(
                            color: theme.ctaBg,
                            borderRadius: BorderRadius.circular(QC.rPill),
                          ),
                          child: Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Flexible(
                                child: Text(
                                  context.tr('Shop now'),
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: TextStyle(
                                    color: theme.ctaInk,
                                    fontWeight: FontWeight.w800,
                                    fontSize: 14,
                                  ),
                                ),
                              ),
                              const SizedBox(width: 6),
                              Icon(
                                LucideIcons.chevronRight,
                                color: theme.ctaInk,
                                size: 20,
                              ),
                            ],
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                // The drawing, unless a picture takes its place.
                if (animation == null && festival.imageUrl == null && theme.key != 'custom') ...[
                  const SizedBox(width: 12),
                  ExcludeSemantics(
                    child: SizedBox(width: MediaQuery.sizeOf(context).width < 360 ? 110 : 140, height: MediaQuery.sizeOf(context).width < 360 ? 110 : 140, child: CustomPaint(painter: FestivalMotifPainter(theme))),
                  ),
                ],
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _Header extends ConsumerWidget {
  const _Header();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final place = ref.watch(deliveryPlaceProvider);
    final title = place == null
        ? context.tr('Choose location')
        : '${context.tr(place.label)} · ${place.area}';
    return Row(
      children: [
        Expanded(
          child: GestureDetector(
            behavior: HitTestBehavior.opaque,
            onTap: () => context.push('/addresses'),
            child: Row(
              children: [
                Container(
                  width: 48,
                  height: 48,
                  decoration: const BoxDecoration(
                    color: Pal.yellow,
                    shape: BoxShape.circle,
                  ),
                  child: const Icon(LucideIcons.mapPin, color: Pal.ink),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        context.tr('DELIVER TO'),
                        style: TextStyle(
                          fontSize: 12,
                          letterSpacing: 1.6,
                          color: context.pal.mutedOnGround,
                          fontWeight: FontWeight.w800,
                        ),
                      ),
                      Text(
                        title,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(
                          fontWeight: FontWeight.w800,
                          fontSize: 16,
                          color: context.pal.onGround,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ),
        const SizedBox(width: 12),
        CircleIconButton(
          icon: LucideIcons.bell,
          tooltip: context.tr('Notifications'),
          badgeCount: ref.watch(unreadCountProvider).value ?? 0,
          onPressed: () => context.push('/notifications'),
        ),
      ],
    );
  }
}

/// The deals running today, a few at a time in a row that moves on by itself (and can be swiped). Hidden when nothing is on offer.
class _TodaysDeals extends StatelessWidget {
  const _TodaysDeals({required this.products, required this.onSeeAll});
  final List<Product> products;
  final VoidCallback onSeeAll;

  static const _width = 140.0;

  @override
  Widget build(BuildContext context) {
    final deals = [for (final p in products) if (p.discountPct > 0) p].take(10).toList();
    if (deals.isEmpty) return const SizedBox.shrink();
    final maxOff = deals.fold<int>(0, (m, x) => x.discountPct > m ? x.discountPct : m);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 8),
          child: SectionHeader(
            context.tr('Today’s deals'),
            subtitle: context.tr('Up to {n}% off', {'n': '$maxOff'}),
            action: context.tr('See all'),
            onAction: onSeeAll,
          ),
        ),
        SizedBox(
          height: 190,
          child: AutoRail(
            padding: QC.gutter,
            widths: [for (final _ in deals) _width],
            itemBuilder: (_, i) => SizedBox(width: _width, child: ProductCard(deals[i])),
          ),
        ),
      ],
    );
  }
}

/// A way into the whole catalogue.
class _AllItemsTile extends StatelessWidget {
  const _AllItemsTile({required this.onTap});
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => SizedBox(
    height: 56,
    child: _Tile(
      color: Pal.yellow,
      onTap: onTap,
      title: context.tr('All items'),
      subtitle: context.tr('Browse the full catalogue'),
      fg: Pal.ink,
    ),
  );
}

class _Tile extends StatelessWidget {
  const _Tile({
    required this.color,
    required this.fg,
    required this.title,
    required this.subtitle,
    required this.onTap,
  });
  final Color color, fg;
  final String title, subtitle;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => GestureDetector(
    onTap: onTap,
    child: Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 14),
      decoration: BoxDecoration(
        color: color,
        borderRadius: BorderRadius.circular(QC.rCard),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            title,
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(
              color: fg,
              fontSize: 15,
              fontWeight: FontWeight.w900,
            ),
          ),
          const SizedBox(height: 2),
          Text(
            subtitle,
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(color: fg, fontSize: 11),
          ),
        ],
      ),
    ),
  );
}

class _CategoryRow extends ConsumerWidget {
  const _CategoryRow();

  static const _borders = [
    AppCategoryGradients.vegetables,
    AppCategoryGradients.fruits,
    AppCategoryGradients.dairy,
    AppCategoryGradients.grains,
  ];

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final p = context.pal;
    final cats = ref.watch(categoriesProvider);
    final today = ref.watch(activeFestivalProvider);
    final festive = today == null ? null : themeOfFestival(today);
    return cats.when(
      loading: () => Row(
        children: [
          for (var i = 0; i < 4; i++) ...[
            if (i > 0) const SizedBox(width: 10),
            const Expanded(
              child: AspectRatio(aspectRatio: 1, child: SkeletonBox(height: 80, radius: QC.rCard)),
            ),
          ],
        ],
      ),
      error: (e, _) => ErrorState(
        error: e,
        compact: true,
        onRetry: () => ref.invalidate(categoriesProvider),
      ),
      data: (list) {
        final shown = list.where((c) => c.parentId == null).take(4).toList();
        return Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            for (var i = 0; i < 4; i++) ...[
              if (i > 0) const SizedBox(width: 10),
              Expanded(
                child: i >= shown.length
                    ? const SizedBox.shrink()
                    : GestureDetector(
                        onTap: () => context.push('/category/${shown[i].id}'),
                        child: Column(
                          children: [
                            // The whole picture, inside a gradient border.
                            AspectRatio(
                              aspectRatio: 1,
                              child: DecoratedBox(
                                decoration: BoxDecoration(
                                  gradient: festive == null
                                      ? _borders[i].background
                                      : LinearGradient(colors: [festive.m1, festive.bg]),
                                  borderRadius: BorderRadius.circular(QC.rCard),
                                ),
                                child: Padding(
                                  padding: const EdgeInsets.all(3),
                                  child: DecoratedBox(
                                    decoration: BoxDecoration(
                                      color: p.tiles[i],
                                      borderRadius: BorderRadius.circular(QC.rCard - 3),
                                    ),
                                    child: LayoutBuilder(
                                      builder: (context, box) => CategoryArt(
                                        shown[i],
                                        size: box.maxWidth,
                                        iconSize: 30,
                                        radius: QC.rCard - 3,
                                        color: Pal.ink,
                                      ),
                                    ),
                                  ),
                                ),
                              ),
                            ),
                            const SizedBox(height: 6),
                            Text(
                              categoryLabel(context, shown[i]),
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 12),
                            ),
                          ],
                        ),
                      ),
              ),
            ],
          ],
        );
      },
    );
  }
}
