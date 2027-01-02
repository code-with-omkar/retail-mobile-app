import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:lucide_icons_flutter/lucide_icons.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/models.dart';
import '../../data/repositories/offers_repository.dart';
import 'festival_card.dart';
import 'offers_controller.dart';
import 'offers_widgets.dart';
import 'sale_countdown.dart';

/// The colour an offer's products sit on: its festival or card design, else the colour of its animation, else a warm yellow.
Color offerBackground(Offer o) => o.cardColor ?? themeOfOffer(o)?.bg ?? o.cardAnimation?.color ?? const Color(0xFFFFE680);

/// Words that read on [offerBackground].
Color offerInk(Offer o) => (o.cardColor == null ? themeOfOffer(o)?.ink : null) ?? (offerBackground(o).computeLuminance() > .35 ? Pal.ink : Colors.white);

/// How many products an offer shows on Home before "See all products".
const homeOfferProducts = 3;

const _tileHeight = 192.0, _seeAllHeight = 44.0;

/// A discount with products shows them under its card, on its own colour.
bool showsProducts(Offer o) => o.discountPercent > 0 && o.running && o.productIds.isNotEmpty;

/// The height an [OfferBlock] adds around and under its card.
double offerBlockExtra(Offer o) => 8 + _tileHeight + (o.productIds.length > homeOfferProducts ? 4 + _seeAllHeight : 0) + 8;

/// A product on its own small card, so it reads on any colour.
class _Tile extends StatelessWidget {
  const _Tile(this.product);
  final Product product;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(5),
    decoration: BoxDecoration(color: context.pal.card, borderRadius: BorderRadius.circular(16)),
    child: ProductCard(product),
  );
}

/// An offer on Home: its card, up to three of its products and the way to the rest.
class OfferBlock extends ConsumerWidget {
  const OfferBlock(this.offer, {super.key, required this.card});
  final Offer offer;
  final Widget card;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final products = ref.watch(offerProductsProvider(offer.productIds.take(homeOfferProducts).join(','))).value ?? const <Product>[];
    // The picture runs edge to edge; only the part under it is the offer's colour.
    return Container(
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(color: offerBackground(offer), borderRadius: BorderRadius.circular(QC.rBanner)),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Expanded(child: card),
          const SizedBox(height: 8),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 8),
            child: SizedBox(
            height: _tileHeight,
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                for (var i = 0; i < homeOfferProducts; i++) ...[
                  if (i > 0) const SizedBox(width: 6),
                  Expanded(child: i < products.length ? _Tile(products[i]) : const SizedBox.shrink()),
                ],
              ],
            ),
          ),
          ),
          if (offer.productIds.length > homeOfferProducts) ...[
            const SizedBox(height: 4),
            SizedBox(
              height: _seeAllHeight,
              child: TextButton.icon(
                onPressed: () => context.push('/offer/${offer.id}/products'),
                iconAlignment: IconAlignment.end,
                icon: Icon(LucideIcons.chevronRight, size: 18, color: offerInk(offer)),
                label: Text(context.tr('See all products'), style: TextStyle(color: offerInk(offer), fontWeight: FontWeight.w900)),
              ),
            ),
          ],
          const SizedBox(height: 8),
        ],
      ),
    );
  }
}

/// Every product of one offer on the offer's colour, with the offer's details on top.
class OfferProductsScreen extends ConsumerWidget {
  const OfferProductsScreen(this.id, {super.key});
  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final loaded = ref.watch(offerProvider(id));
    final offer = loaded.value;
    if (offer == null) {
      return AppScaffold(
        appBar: appTopBar(context, context.tr('Offer')),
        body: loaded.when(
          loading: () => const Center(child: CircularProgressIndicator()),
          error: (e, _) => ErrorState(error: e, onRetry: () => ref.invalidate(offerProvider(id))),
          data: (_) => EmptyState(icon: LucideIcons.tag, title: context.tr('This offer is no longer available.'), message: context.tr('Look at the offers on the home screen.'), actionLabel: context.tr('Go to home'), onAction: () => context.go('/')),
        ),
      );
    }
    final background = offerBackground(offer), ink = offerInk(offer);
    final products = ref.watch(offerProductsProvider(offer.productIds.join(',')));
    final marathi = context.isMarathi;
    final body = offer.bodyIn(marathi);
    final scale = MediaQuery.textScalerOf(context).scale(1).clamp(1.0, 1.6);
    return Scaffold(
      backgroundColor: background,
      appBar: AppBar(backgroundColor: background, foregroundColor: ink, elevation: 0, scrolledUnderElevation: 0, title: Text(context.tr('Offer'), style: TextStyle(color: ink))),
      body: LayoutBuilder(
        builder: (context, size) => CustomScrollView(
          slivers: [
            SliverPadding(
              padding: const EdgeInsets.fromLTRB(QC.gutter, 0, QC.gutter, 14),
              sliver: SliverList.list(
                children: [
                  OfferHero(offer, width: size.maxWidth - 2 * QC.gutter),
                  if (offer.showCountdown && offer.running && offer.endsAt != null)
                    SaleCountdown(endsAt: offer.endsAt!, padding: const EdgeInsets.only(top: 10)),
                  const SizedBox(height: 12),
                  Text(offer.titleIn(marathi), style: TextStyle(color: ink, fontSize: 24, fontWeight: FontWeight.w900, height: 1.15)),
                  if (offer.discountPercent > 0) ...[
                    const SizedBox(height: 6),
                    Text(context.tr('{n}% off', {'n': '${offer.discountPercent}'}), style: TextStyle(color: ink, fontSize: 18, fontWeight: FontWeight.w900)),
                  ],
                  if (offer.endsAt != null) ...[
                    const SizedBox(height: 2),
                    Text(offer.running ? context.tr('Ends {date}', {'date': offerDate(offer.endsAt!)}) : context.tr('Offer has ended'), style: TextStyle(color: ink, fontWeight: FontWeight.w700)),
                  ],
                  if (body != null && body.isNotEmpty) ...[
                    const SizedBox(height: 8),
                    Text(body, style: TextStyle(color: ink, fontSize: 14, height: 1.35)),
                  ],
                ],
              ),
            ),
            SliverPadding(
              padding: const EdgeInsets.fromLTRB(QC.gutter, 0, QC.gutter, 24),
              sliver: products.value == null
                  ? SliverToBoxAdapter(child: Center(child: CircularProgressIndicator(color: ink)))
                  : products.value!.isEmpty
                  ? SliverToBoxAdapter(child: Text(context.tr('These products are not sold at your store.'), style: TextStyle(color: ink, fontWeight: FontWeight.w700)))
                  : SliverGrid.builder(
                      gridDelegate: SliverGridDelegateWithMaxCrossAxisExtent(maxCrossAxisExtent: 190, mainAxisExtent: _tileHeight * scale, mainAxisSpacing: 10, crossAxisSpacing: 10),
                      itemCount: products.value!.length,
                      itemBuilder: (_, i) => _Tile(products.value![i]),
                    ),
            ),
          ],
        ),
      ),
    );
  }
}
