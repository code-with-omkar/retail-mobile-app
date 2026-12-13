import 'package:lucide_icons_flutter/lucide_icons.dart';
import 'package:flutter/material.dart';

import '../../data/repositories/ads_repository.dart';
import '../ads/ad_banner.dart';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/analytics.dart';
import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/models.dart';
import '../../data/providers.dart';
import 'cart_controller.dart';
import 'coupon_box.dart';
import 'featured_coupons.dart';
import 'coupon_controller.dart';
import 'cart_problems.dart';

class CartScreen extends ConsumerStatefulWidget {
  const CartScreen({super.key});

  @override
  ConsumerState<CartScreen> createState() => _CartScreenState();
}

class _CartScreenState extends ConsumerState<CartScreen> {
  @override
  void initState() {
    super.initState();
    // A cart changed on another phone, or prices that moved, show up when the cart opens.
    Future.microtask(
      () => mounted ? ref.read(cartProvider.notifier).reload() : null,
    );
    ref.read(analyticsProvider).track(Track.cartOpen);
  }

  @override
  Widget build(BuildContext context) {
    final t = ref.watch(cartTotalsProvider);
    final p = context.pal;
    return AppScaffold(
      appBar: appTopBar(
        context,
        context.tr('Your cart'),
        actions: [
          if (!t.isEmpty)
            TextButton(
              onPressed: () => ref.read(cartProvider.notifier).clear(),
              child: Text(context.tr('Clear')),
            ),
        ],
      ),
      body: t.isEmpty
          ? Column(
              children: [
                const Padding(
                  padding: EdgeInsets.symmetric(horizontal: QC.gutter),
                  child: CartNoticeCard(),
                ),
                Expanded(
                  child: EmptyState(
                    icon: LucideIcons.shoppingBag,
                    title: context.tr('Your cart is empty'),
                    message: context.tr('Add fresh groceries to get started.'),
                    actionLabel: context.tr('Start shopping'),
                    onAction: () => context.go('/'),
                  ),
                ),
              ],
            )
          : ListView(
              padding: const EdgeInsets.fromLTRB(QC.gutter, 4, QC.gutter, 24),
              children: [
                const AdBanner(AdPlace.cartTop, padding: EdgeInsets.only(bottom: 12)),
                const CartNoticeCard(),
                const CartProblemsCard(),
                _StoreLine(ref.watch(selectedStoreProvider).value),
                if (t.feesKnown && t.freeDeliveryThreshold > 0) _Banner(t),
                const SizedBox(height: 16),
                Surface(
                  padding: const EdgeInsets.symmetric(vertical: 6),
                  child: Column(
                    children: [
                      for (var i = 0; i < t.lines.length; i++) ...[
                        if (i > 0) Divider(color: p.border),
                        _LineTile(t.lines[i], ref),
                      ],
                    ],
                  ),
                ),
                const SizedBox(height: 16),
                const AdBanner(
                  AdPlace.cartMiddle,
                  padding: EdgeInsets.only(bottom: 12),
                ),
                const FeaturedCoupons(),
                const CouponBox(),
                const SizedBox(height: 16),
                Surface(
                  child: Column(
                    children: [
                      BillRow(context.tr('Item total'), rupees(t.subtotal)),
                      if (t.feesKnown) ...[
                        BillRow(
                          context.tr('Delivery fee'),
                          t.delivery == 0
                              ? context.tr('FREE')
                              : rupees(t.delivery),
                          accent: t.delivery == 0,
                        ),
                        BillRow(context.tr('Handling fee'), rupees(t.handling)),
                      ],
                      if (ref.watch(couponProvider).applied)
                        BillRow(
                          context.tr('Coupon ({code})', {
                            'code': ref.watch(couponProvider).code ?? '',
                          }),
                          '−${rupees(ref.watch(couponProvider).discount)}',
                          accent: true,
                        ),
                      Divider(color: p.border),
                      BillRow(
                        context.tr('To pay'),
                        rupees(t.total - ref.watch(couponProvider).discount),
                        bold: true,
                      ),
                      if (t.savings > 0) ...[
                        const SizedBox(height: 8),
                        Container(
                          width: double.infinity,
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color: Pal.green.withValues(
                              alpha: p.dark ? .18 : .3,
                            ),
                            borderRadius: BorderRadius.circular(QC.rField),
                          ),
                          child: Text(
                            context.tr('You are saving {amt} on this order', {
                              'amt': rupees(t.savings),
                            }),
                            style: TextStyle(
                              color: p.dark
                                  ? Pal.green
                                  : const Color(0xFF006B22),
                              fontWeight: FontWeight.w800,
                              fontSize: 13,
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
                const AdBanner(AdPlace.cartBottom, padding: EdgeInsets.only(top: 16)),
              ],
            ),
      bottom: t.isEmpty
          ? null
          : SafeArea(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(QC.gutter, 8, QC.gutter, 12),
                child: PillButton(
                  '${context.tr('Checkout')} · ${rupees(t.total - ref.watch(couponProvider).discount)}',
                  arrow: true,
                  onPressed: () => context.push('/checkout'),
                ),
              ),
            ),
    );
  }
}

class _Banner extends StatelessWidget {
  const _Banner(this.t);
  final CartTotals t;

  @override
  Widget build(BuildContext context) {
    final unlocked = t.awayFromFreeDelivery <= 0;
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: context.pal.dark ? Pal.yellow : const Color(0xFFFFF4D6),
        borderRadius: BorderRadius.circular(QC.rCard),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            unlocked
                ? context.tr('You unlocked free delivery!')
                : context.tr('Add {amt} more for free delivery', {
                    'amt': rupees(t.awayFromFreeDelivery),
                  }),
            style: const TextStyle(
              color: Pal.ink,
              fontWeight: FontWeight.w900,
              fontSize: 15,
            ),
          ),
          const SizedBox(height: 10),
          ClipRRect(
            borderRadius: BorderRadius.circular(6),
            child: LinearProgressIndicator(
              value: unlocked
                  ? 1
                  : (t.subtotal / t.freeDeliveryThreshold).clamp(0, 1),
              minHeight: 8,
              backgroundColor: Pal.ink.withValues(alpha: .12),
              color: context.pal.dark ? Pal.ink : Pal.green,
            ),
          ),
        ],
      ),
    );
  }
}

/// Which store the cart is from (one cart belongs to one store).
class _StoreLine extends StatelessWidget {
  const _StoreLine(this.store);
  final NearestStore? store;

  @override
  Widget build(BuildContext context) => store == null
      ? const SizedBox.shrink()
      : Padding(
          padding: const EdgeInsets.only(bottom: 12),
          child: Row(
            children: [
              Icon(
                LucideIcons.store,
                size: 18,
                color: context.pal.mutedOnGround,
              ),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  context.tr('From {store}', {'store': store!.name}),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    color: context.pal.mutedOnGround,
                    fontWeight: FontWeight.w800,
                  ),
                ),
              ),
            ],
          ),
        );
}

class _LineTile extends StatelessWidget {
  const _LineTile(this.line, this.ref);
  final CartLine line;
  final WidgetRef ref;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final product = line.product;
    return Dismissible(
      key: ValueKey(line.key),
      direction: DismissDirection.endToStart,
      onDismissed: (_) => ref.read(cartProvider.notifier).delete(line.key),
      background: Container(
        alignment: Alignment.centerRight,
        padding: const EdgeInsets.only(right: 24),
        color: Pal.pink,
        child: const Icon(LucideIcons.trash2, color: Colors.white),
      ),
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () => context.push('/product/${product.id}'),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          child: Row(
            children: [
              ProductThumb(product, size: 64),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      productName(context, product),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: p.onCard,
                        fontWeight: FontWeight.w800,
                        fontSize: 15,
                      ),
                    ),
                    Text(
                      line.unitLabel,
                      style: TextStyle(color: p.mutedOnCard, fontSize: 12),
                    ),
                    const SizedBox(height: 4),
                    PriceText(line.unitPrice, mrp: line.unitMrp, size: 16),
                  ],
                ),
              ),
              QuantityControl(product, line: line),
            ],
          ),
        ),
      ),
    );
  }
}
