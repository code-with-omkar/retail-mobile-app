import 'package:lucide_icons_flutter/lucide_icons.dart';
import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/models.dart';
import '../../data/repositories/offers_repository.dart';
import '../animation/media_slot.dart';
import 'card_extras.dart';
import 'festival_card.dart';
import 'auto_rail.dart';
import 'offer_products.dart';
import 'offers_controller.dart';
import 'picture_shapes.dart';
import 'sale_countdown.dart';

/// The picture of an offer, or a plain coloured block when it has none or it cannot be loaded.
class OfferImage extends StatelessWidget {
  const OfferImage(
    this.url, {
    super.key,
    this.height = 150,
    this.radius = QC.rBanner,
  });
  final String? url;
  final double height, radius;

  @override
  Widget build(BuildContext context) {
    final fallback = Container(
      height: height,
      color: Pal.yellow,
      alignment: Alignment.center,
      child: const Icon(LucideIcons.tag, color: Pal.ink, size: 40),
    );
    return ClipRRect(
      borderRadius: BorderRadius.circular(radius),
      child: url == null
          ? fallback
          : CachedNetworkImage(
              imageUrl: url!,
              height: height,
              width: double.infinity,
              fit: BoxFit.cover,
              placeholder: (_, _) => fallback,
              errorWidget: (_, _, _) => fallback,
            ),
    );
  }
}

/// The countdown of the sale that ends soonest among the offers that ask for one. Hidden when there is none.
class HomeSaleCountdown extends ConsumerWidget {
  const HomeSaleCountdown({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final now = DateTime.now();
    final counting = [
      for (final o in ref.watch(activeOffersProvider).value ?? const <Offer>[])
        if (o.showCountdown && o.endsAt != null && o.endsAt!.isAfter(now)) o,
    ]..sort((a, b) => a.endsAt!.compareTo(b.endsAt!));
    final offer = counting.firstOrNull;
    if (offer == null) return const SizedBox.shrink();
    return SaleCountdown(
      key: ValueKey(offer.id),
      endsAt: offer.endsAt!,
      title: offer.titleIn(context.isMarathi),
      padding: const EdgeInsets.fromLTRB(QC.gutter, 12, QC.gutter, 0),
      onTap: () => context.push('/offer/${offer.id}'),
    );
  }
}

/// The offers running at the store, as banners you swipe through. Hidden when there are none.
class OffersRail extends ConsumerWidget {
  const OffersRail({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final offers = ref.watch(activeOffersProvider).value ?? const <Offer>[];
    if (offers.isEmpty) return const SizedBox.shrink();
    final marathi = context.isMarathi;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 8),
          child: SectionHeader(context.tr('Offers for you')),
        ),
        LayoutBuilder(
          builder: (context, constraints) {
            final room = constraints.maxWidth - 2 * QC.gutter;
            double widthOf(Offer o) {
              if (showsProducts(o)) return room * (offers.length == 1 ? 1 : 0.94);
              if (_offerCardHeight(o, room) == _slimHeight) return 196;
              return room * (offers.length == 1 ? 1 : 0.86);
            }

            double heightOf(Offer o) => showsProducts(o) ? _offerCardHeight(o, widthOf(o) - 16) + offerBlockExtra(o) : _offerCardHeight(o, widthOf(o));

            return SizedBox(
              height: offers.map(heightOf).reduce((a, b) => a > b ? a : b),
              child: AutoRail(
                padding: QC.gutter,
                widths: [for (final o in offers) widthOf(o)],
                onShow: ref.read(frontOfferProvider.notifier).show,
                itemBuilder: (context, i) {
                  final offer = offers[i];
                  final card = Semantics(
                    button: true,
                    label: offer.titleIn(marathi),
                    child: GestureDetector(
                      behavior: HitTestBehavior.opaque,
                      onTap: () => context.push('/offer/${offer.id}'),
                      child: _OfferCard(offer, i, slim: _offerCardHeight(offer, widthOf(offer)) == _slimHeight),
                    ),
                  );
                  return Align(
                    alignment: Alignment.topLeft,
                    child: SizedBox(width: widthOf(offer), height: heightOf(offer), child: showsProducts(offer) ? OfferBlock(offer, card: card) : card),
                  );
                },
              ),
            );
          },
        ),
      ],
    );
  }
}

/// An offer's banner: its festival card, its slim strip or its picture with the title on it.
class _OfferCard extends StatelessWidget {
  const _OfferCard(this.offer, this.index, {required this.slim});
  final Offer offer;
  final int index;
  final bool slim;

  @override
  Widget build(BuildContext context) {
    final marathi = context.isMarathi;
    return LayoutBuilder(
      builder: (context, size) => Ribbon(offer.ribbon, child: OfferMedia(offer, child: themeOfOffer(offer) != null
          ? FestivalCard(offer, height: size.maxHeight)
          : slim
          ? _SlimOffer(offer, index)
          : Stack(
                              fit: StackFit.expand,
                              children: [
                                OfferImage(offer.imageUrl, height: size.maxHeight),
                                Positioned.fill(
                                  child: DecoratedBox(
                                    decoration: BoxDecoration(
                                      borderRadius: BorderRadius.circular(QC.rBanner),
                                      gradient: const LinearGradient(
                                        begin: Alignment.topCenter,
                                        end: Alignment.bottomCenter,
                                        colors: [
                                          Colors.transparent,
                                          Color(0xCC000000),
                                        ],
                                      ),
                                    ),
                                  ),
                                ),
                                Positioned(
                                  left: 14,
                                  right: 14,
                                  bottom: 12,
                                  child: Row(
                                    crossAxisAlignment: CrossAxisAlignment.end,
                                    children: [
                                      Expanded(
                                        child: Text(
                                          offer.titleIn(marathi),
                                          maxLines: 2,
                                          overflow: TextOverflow.ellipsis,
                                          style: const TextStyle(
                                            color: Colors.white,
                                            fontSize: 18,
                                            fontWeight: FontWeight.w900,
                                            height: 1.15,
                                          ),
                                        ),
                                      ),
                                      if (offer.discountPercent > 0)
                                        Container(
                                          margin: const EdgeInsets.only(
                                            left: 8,
                                          ),
                                          padding: const EdgeInsets.symmetric(
                                            horizontal: 10,
                                            vertical: 5,
                                          ),
                                          decoration: BoxDecoration(
                                            color: Pal.yellow,
                                            borderRadius: BorderRadius.circular(
                                              QC.rPill,
                                            ),
                                          ),
                                          child: Text(
                                            context.tr('{n}% off', {
                                              'n': '${offer.discountPercent}',
                                            }),
                                            style: const TextStyle(
                                              color: Pal.ink,
                                              fontWeight: FontWeight.w900,
                                              fontSize: 13,
                                            ),
                                          ),
                                        ),
                                    ],
                                  ),
                                ),
                              ],
                            ))),
    );
  }
}

/// The offer's card across a page, in the shape of its picture when a size was chosen.
class OfferHero extends StatelessWidget {
  const OfferHero(this.offer, {super.key, required this.width});
  final Offer offer;
  final double width;

  @override
  Widget build(BuildContext context) {
    final themed = themeOfOffer(offer) != null;
    final height = _shapedHeight(offer, width) ?? (themed ? 176.0 : 190.0);
    return SizedBox(
      width: width,
      height: height,
      child: Ribbon(offer.ribbon, child: OfferMedia(offer, showTitle: false, child: themed ? FestivalCard(offer, height: height) : OfferImage(offer.imageUrl, height: height))),
    );
  }
}

String offerDate(DateTime at) {
  const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
  return '${at.day} ${months[at.month - 1]}';
}

const _slimHeight = 68.0;

/// The height a chosen picture size gives at this width; null when there is no size or nothing to shape.
double? _shapedHeight(Offer o, double width) {
  final ratio = pictureRatio(o.pictureShape);
  final hasMedia = o.imageUrl != null || o.cardAnimation != null || o.festival?.imageUrl != null;
  return ratio == null || !hasMedia ? null : width / ratio;
}

double _offerCardHeight(Offer o, double width) => _shapedHeight(o, width) ??
    (themeOfOffer(o) != null || o.cardAnimation != null ? 176 : (o.imageUrl != null ? 150 : _slimHeight));

/// The offer's own card, or its animation, picture or video from the portal on its colour with the title over it.
class OfferMedia extends StatelessWidget {
  const OfferMedia(this.offer, {super.key, required this.child, this.radius = QC.rBanner, this.showTitle = true});
  final Offer offer;
  final Widget child;
  final double radius;

  /// The title over the media; the offer page writes it below, so it leaves it out.
  final bool showTitle;

  @override
  Widget build(BuildContext context) {
    final file = offer.cardAnimation;
    if (file == null) return child;
    return ClipRRect(
      borderRadius: BorderRadius.circular(radius),
      child: MediaSlot(
        file,
        fallback: child,
        overlay: !showTitle ? null : Align(
          alignment: Alignment.bottomLeft,
          child: Container(
            width: double.infinity,
            padding: const EdgeInsets.fromLTRB(14, 22, 14, 12),
            decoration: const BoxDecoration(gradient: LinearGradient(begin: Alignment.topCenter, end: Alignment.bottomCenter, colors: [Colors.transparent, Color(0xB3141118)])),
            child: Text(offer.titleIn(context.isMarathi), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(color: Colors.white, fontSize: 18, fontWeight: FontWeight.w900, height: 1.15)),
          ),
        ),
      ),
    );
  }
}

/// The v4 offer card for an offer without a picture: a tinted 68px strip with an icon, the title and one small line.
class _SlimOffer extends StatelessWidget {
  const _SlimOffer(this.offer, this.index);
  final Offer offer;
  final int index;

  static const _tints = [
    Color(0xFFFFF4D6),
    Color(0xFFE7F6E7),
    Color(0xFFEAF2FF),
    Color(0xFFFFECE6),
  ];

  @override
  Widget build(BuildContext context) {
    final marathi = context.isMarathi;
    final dark = context.pal.dark;
    final line = offer.discountPercent > 0
        ? context.tr('{n}% off', {'n': '${offer.discountPercent}'})
        : offer.bodyIn(marathi);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      decoration: BoxDecoration(
        color: dark ? context.pal.card : _tints[index % _tints.length],
        borderRadius: BorderRadius.circular(QC.rBanner),
      ),
      child: Row(
        children: [
          Container(
            width: 34,
            height: 34,
            decoration: const BoxDecoration(
              color: Colors.white,
              shape: BoxShape.circle,
            ),
            child: const Icon(LucideIcons.tag, size: 18, color: Pal.ink),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  offer.titleIn(marathi),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    color: context.pal.onCard,
                    fontSize: 14,
                    fontWeight: FontWeight.w800,
                  ),
                ),
                if (line != null && line.isNotEmpty)
                  Text(
                    line,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      color: context.pal.mutedOnCard,
                      fontSize: 11,
                    ),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

/// What the customer bought at this store before, to put back in the cart quickly. Hidden when there is nothing yet.
class BoughtBeforeRail extends ConsumerWidget {
  const BoughtBeforeRail({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final products = ref.watch(boughtBeforeProvider).value ?? const <Product>[];
    if (products.isEmpty) return const SizedBox.shrink();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 8),
          child: SectionHeader(context.tr('Forgot something?')),
        ),
        SizedBox(
          height: 182,
          child: ListView.separated(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: QC.gutter),
            itemCount: products.length,
            separatorBuilder: (_, _) => const SizedBox(width: 12),
            itemBuilder: (_, i) =>
                SizedBox(width: 140, child: ProductCard(products[i])),
          ),
        ),
      ],
    );
  }
}

/// Shows an offer that asked to be shown when the app opens, once per run of the app. Called when the offers have loaded.
Future<void> showLoadOfferIfAny(
  BuildContext context,
  WidgetRef ref,
  List<Offer> offers,
) async {
  final shown = ref.read(shownLoadOffersProvider);
  final next = offers
      .where((o) => o.showOnLoad && !shown.contains(o.id))
      .firstOrNull;
  if (next == null) return;
  ref.read(shownLoadOffersProvider.notifier).mark(next.id);
  final marathi = context.isMarathi;
  if (next.animation != null) {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (context.mounted) playCelebration(context, next.animation);
    });
  }
  final open = await showDialog<bool>(
    context: context,
    builder: (dialogContext) => Dialog(
      backgroundColor: Colors.transparent,
      insetPadding: const EdgeInsets.all(24),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            decoration: BoxDecoration(
              color: dialogContext.pal.card,
              borderRadius: BorderRadius.circular(QC.rCard),
            ),
            clipBehavior: Clip.antiAlias,
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Ribbon(next.ribbon, child: OfferImage(next.imageUrl, height: 190, radius: 0)),
                Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text(
                        next.titleIn(marathi),
                        style: TextStyle(
                          color: dialogContext.pal.onCard,
                          fontSize: 20,
                          fontWeight: FontWeight.w900,
                        ),
                      ),
                      if (next.discountPercent > 0) ...[
                        const SizedBox(height: 4),
                        Text(
                          dialogContext.tr('{n}% off', {
                            'n': '${next.discountPercent}',
                          }),
                          style: const TextStyle(
                            color: Pal.ink,
                            fontWeight: FontWeight.w900,
                          ),
                        ),
                      ],
                      if (next.bodyIn(marathi) != null) ...[
                        const SizedBox(height: 6),
                        Text(
                          next.bodyIn(marathi)!,
                          style: TextStyle(
                            color: dialogContext.pal.mutedOnCard,
                          ),
                        ),
                      ],
                      const SizedBox(height: 14),
                      PillButton(
                        dialogContext.tr('See the offer'),
                        onPressed: () => Navigator.of(dialogContext).pop(true),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 8),
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: Text(
              dialogContext.tr('Close'),
              style: const TextStyle(color: Colors.white),
            ),
          ),
        ],
      ),
    ),
  );
  if (open == true && context.mounted) context.push('/offer/${next.id}');
}
