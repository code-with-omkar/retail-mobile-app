import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/models.dart';
import '../../data/providers.dart';
import '../../data/repositories/festival_repository.dart' show hexColor, readableOn;
import '../../data/repositories/home_sections_repository.dart';
import '../../data/repositories/offers_repository.dart' show Offer;
import '../offers/offers_controller.dart';
import '../offers/offers_widgets.dart' show StorePill, storeLabel;
import '../orders/orders_controller.dart';

const double _cellHeight = 190;
const double _gap = 12;

/// Picks for the customer: products from the categories they bought from before, without what they already bought.
/// Falls back to what is popular nearby when they have no history.
final onlyForYouProvider = FutureProvider.autoDispose<List<Product>>((ref) async {
  final bought = ref.watch(boughtBeforeProvider).value ?? const <Product>[];
  final boughtIds = {for (final p in bought) p.id};
  final storeId = ref.watch(selectedStoreProvider).value?.id;
  final catalog = ref.watch(catalogRepositoryProvider);
  final picks = <Product>[];
  try {
    for (final categoryId in {for (final p in bought) p.categoryId}.take(3)) {
      final page = await catalog.products(storeId: storeId, categoryId: categoryId, carriedOnly: storeId != null, pageSize: 12);
      picks.addAll(page.items.where((p) => !boughtIds.contains(p.id)));
    }
  } catch (_) {
    // A failed category falls back to the popular row below.
  }
  if (picks.isEmpty) {
    final popular = ref.watch(popularProductsProvider).value ?? const <Product>[];
    picks.addAll(popular.where((p) => !boughtIds.contains(p.id)));
  }
  final seen = <String>{};
  return [for (final p in picks) if (seen.add(p.id)) p].take(12).toList();
});

/// The Home sections an administrator has chosen for this store, in their order, each with its own colour, box size and rows.
class HomeSections extends ConsumerWidget {
  const HomeSections({super.key, required this.onSeeAllDeals});
  final VoidCallback onSeeAllDeals;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final sections = ref.watch(homeSectionsProvider).value ?? HomeSectionConfig.defaults;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [for (final s in sections) _Section(s, onSeeAllDeals: onSeeAllDeals)]);
  }
}

class _Section extends ConsumerWidget {
  const _Section(this.config, {required this.onSeeAllDeals});
  final HomeSectionConfig config;
  final VoidCallback onSeeAllDeals;

  /// The offers this section draws from: the attached one, or (Special offer with none attached) every running offer in every store.
  List<Offer>? _offers(WidgetRef ref) {
    final id = config.offerId;
    if (id != null) {
      final one = ref.watch(offerProvider(id)).value;
      return one == null ? const [] : [one];
    }
    return config.key == HomeSectionKey.specialOffer ? ref.watch(activeOffersProvider).value ?? const [] : null;
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final offers = config.key == HomeSectionKey.buyAgain ? null : _offers(ref);
    final ids = {for (final o in offers ?? const <Offer>[]) ...o.productIds}.toList();
    final offerProducts = offers == null ? null : (ids.isEmpty ? const <Product>[] : ref.watch(offerProductsProvider(ids.join(','))).value ?? const <Product>[]);
    // Which store's offer each product is in, so a customer can tell where the offer is.
    final labels = <String, String>{};
    if (config.key == HomeSectionKey.specialOffer) {
      for (final o in offers ?? const <Offer>[]) {
        final label = storeLabel(context, o);
        if (label != null) {
          for (final id in o.productIds) {
            labels.putIfAbsent(id, () => label);
          }
        }
      }
    }
    late final List<Product> products;
    late final String title;
    String? subtitle, action;
    VoidCallback? onAction;
    switch (config.key) {
      case HomeSectionKey.buyAgain:
        final last = ref.watch(ordersProvider).value?.firstOrNull;
        products = ref.watch(boughtBeforeProvider).value ?? const [];
        title = context.tr('Buy again');
        subtitle = last == null
            ? context.tr('From your past orders')
            : context.tr('Your last order · {n} items · ₹{amt}', {'n': '${last.itemCount}', 'amt': last.total.toStringAsFixed(0)});
        action = last == null ? null : context.tr('View order');
        onAction = last == null ? null : () => context.push('/order/${last.id}');
      case HomeSectionKey.todaysDeals:
        final deals = offerProducts ?? [for (final p in ref.watch(todaysDealsProvider).value ?? const <Product>[]) if (p.discountPct > 0) p].take(10).toList();
        products = deals;
        title = context.tr('Today’s deals');
        final maxOff = deals.fold<int>(0, (m, x) => x.discountPct > m ? x.discountPct : m);
        subtitle = maxOff > 0 ? context.tr('Up to {n}% off', {'n': '$maxOff'}) : null;
        action = context.tr('See all');
        onAction = onSeeAllDeals;
      case HomeSectionKey.specialOffer:
        products = offerProducts ?? const [];
        title = context.tr('Special offer');
        subtitle = config.offerTitle ?? (offers != null && offers.length == 1 ? offers.single.title : null);
        action = context.tr('See offer');
        onAction = config.offerId == null ? null : () => context.push('/offer/${config.offerId}');
      case HomeSectionKey.onlyForYou:
        products = offerProducts ?? ref.watch(onlyForYouProvider).value ?? const [];
        title = context.tr('Only for you');
        subtitle = context.tr('Picked from what you buy');
    }
    if (products.isEmpty) return const SizedBox.shrink();

    final background = hexColor(config.background);
    final rows = config.rows.clamp(1, 3).clamp(1, products.length);
    final body = Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Padding(
          padding: EdgeInsets.fromLTRB(background == null ? QC.gutter : 14, background == null ? 14 : 0, background == null ? QC.gutter : 14, 8),
          child: SectionHeader(title, subtitle: subtitle, action: action, onAction: onAction),
        ),
        SizedBox(
          height: rows * _cellHeight + (rows - 1) * _gap,
          child: GridView.builder(
            scrollDirection: Axis.horizontal,
            padding: EdgeInsets.symmetric(horizontal: background == null ? QC.gutter : 14),
            itemCount: products.length,
            gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(crossAxisCount: rows, mainAxisSpacing: _gap, crossAxisSpacing: _gap, mainAxisExtent: config.boxWidth),
            itemBuilder: (_, i) {
              final label = labels[products[i].id];
              if (label == null) return ProductCard(products[i]);
              return Stack(children: [ProductCard(products[i]), Positioned(top: 6, left: 6, right: 6, child: Align(alignment: Alignment.topLeft, child: StorePill(label)))]);
            },
          ),
        ),
      ],
    );
    if (background == null) return body;
    // On a coloured band the text and prices use the palette that reads on it, in either theme.
    final readable = readableOn(background);
    return Theme(
      data: Theme.of(context).copyWith(extensions: [readable == Colors.white ? Pal.darkPal : Pal.light]),
      child: Container(
        margin: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 0),
        padding: const EdgeInsets.symmetric(vertical: 14),
        decoration: BoxDecoration(color: background, borderRadius: BorderRadius.circular(QC.rCard + 4)),
        child: body,
      ),
    );
  }
}
