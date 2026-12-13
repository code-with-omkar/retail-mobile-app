import 'package:flutter/material.dart';
import '../ads/ad_banner.dart';
import '../../data/repositories/ads_repository.dart' show AdPlace;
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:lucide_icons_flutter/lucide_icons.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/models.dart';
import '../../data/providers.dart';
import 'favourites_controller.dart';

/// The products the customer saved to come back to: a header with how many, the products, and a row of suggestions so the page is
/// never bare.
class FavouritesScreen extends ConsumerWidget {
  const FavouritesScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final saved = ref.watch(savedProductsProvider);
    final ids = ref.watch(favouritesProvider);
    return AppScaffold(
      appBar: appTopBar(context, context.tr('Saved items')),
      body: saved.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (e, _) => ErrorState(error: e, onRetry: () => ref.invalidate(savedProductsProvider)),
        data: (products) => CustomScrollView(
          slivers: [
            SliverToBoxAdapter(child: _Header(count: products.length)),
            const SliverToBoxAdapter(child: AdBanner(AdPlace.savedTop, padding: EdgeInsets.fromLTRB(QC.gutter, 0, QC.gutter, 12))),
            if (products.isEmpty)
              SliverToBoxAdapter(
                child: Padding(
                  padding: const EdgeInsets.only(top: 8),
                  child: Column(
                    children: [
                      Container(
                        width: 96,
                        height: 96,
                        decoration: const BoxDecoration(color: Pal.yellow, shape: BoxShape.circle),
                        child: const Icon(LucideIcons.heart, size: 44, color: Pal.ink),
                      ),
                      const SizedBox(height: 20),
                      Text(context.tr(ids.loaded ? 'Nothing saved yet' : 'Loading…'), textAlign: TextAlign.center, style: QC.display(20, color: context.pal.onGround)),
                      const SizedBox(height: 6),
                      Padding(
                        padding: const EdgeInsets.symmetric(horizontal: 32),
                        child: Text(
                          context.tr('Tap the heart on a product to keep it here.'),
                          textAlign: TextAlign.center,
                          style: TextStyle(color: context.pal.mutedOnGround),
                        ),
                      ),
                      const SizedBox(height: 20),
                      SizedBox(
                        width: 240,
                        child: PillButton(context.tr('Browse products'), onPressed: () => context.go('/')),
                      ),
                    ],
                  ),
                ),
              )
            else
              SliverPadding(
                padding: const EdgeInsets.fromLTRB(QC.gutter, 4, QC.gutter, 8),
                sliver: SliverGrid.builder(
                  gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(crossAxisCount: 3, mainAxisSpacing: 12, crossAxisSpacing: 8, mainAxisExtent: 186),
                  itemCount: products.length,
                  itemBuilder: (_, i) => ProductCard(products[i]),
                ),
              ),
            SliverToBoxAdapter(child: _Suggestions(saved: {for (final p in products) p.id})),
            const SliverToBoxAdapter(child: AdBanner(AdPlace.savedBottom, padding: EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 0))),
            const SliverToBoxAdapter(child: SizedBox(height: 24)),
          ],
        ),
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.count});
  final int count;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Padding(
      padding: const EdgeInsets.fromLTRB(QC.gutter, 8, QC.gutter, 14),
      child: Surface(
        child: Row(
          children: [
            Container(
              width: 44,
              height: 44,
              decoration: const BoxDecoration(color: Pal.yellow, shape: BoxShape.circle),
              child: const Icon(LucideIcons.heart, size: 22, color: Pal.ink),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    count == 0 ? context.tr('Your wishlist') : context.tr('{n} saved items', {'n': '$count'}),
                    style: TextStyle(color: p.onCard, fontSize: 16, fontWeight: FontWeight.w900),
                  ),
                  Text(
                    context.tr('Tap the heart on a product to add or remove it.'),
                    style: TextStyle(color: p.mutedOnCard, fontSize: 12),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// Popular products the customer has not saved, in a row. Nothing while they load or when there are none.
class _Suggestions extends ConsumerWidget {
  const _Suggestions({required this.saved});
  final Set<String> saved;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final items = [for (final p in ref.watch(popularProductsProvider).value ?? const <Product>[]) if (!saved.contains(p.id)) p];
    if (items.isEmpty) return const SizedBox.shrink();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 8),
          child: SectionHeader(context.tr('You may also like'), subtitle: context.tr('Popular near you')),
        ),
        SizedBox(
          height: 190,
          child: ListView.separated(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: QC.gutter),
            itemCount: items.length,
            separatorBuilder: (_, _) => const SizedBox(width: 12),
            itemBuilder: (_, i) => SizedBox(width: 140, child: ProductCard(items[i])),
          ),
        ),
      ],
    );
  }
}
