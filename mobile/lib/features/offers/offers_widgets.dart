import 'dart:math' as math;
import 'dart:ui' as ui;

import 'package:lucide_icons_flutter/lucide_icons.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/models.dart';
import '../../data/repositories/offers_repository.dart';
import '../../data/repositories/festival_repository.dart' show readableOn;
import '../animation/media_slot.dart';
import 'card_extras.dart';
import 'festival_card.dart';
import 'auto_rail.dart';
import 'offer_products.dart';
import '../orders/orders_controller.dart';
import 'offers_controller.dart';
import 'picture_shapes.dart';
import 'sale_countdown.dart';
import '../../core/net_image.dart';

/// The picture of an offer, or a plain coloured block when it has none or it cannot be loaded.
class OfferImage extends StatelessWidget {
  const OfferImage(
    this.url, {
    super.key,
    this.height = 150,
    this.radius = QC.rBanner,
    this.fit = BoxFit.cover,
    this.fill = true,
  });
  final String? url;
  final double height, radius;
  final BoxFit fit;

  /// False for a picture laid over another: nothing is drawn while it loads or when it fails.
  final bool fill;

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
          : NetImage(
              imageUrl: url!,
              height: height,
              width: double.infinity,
              fit: fit,
              placeholder: (_, _) => fill ? fallback : const SizedBox.shrink(),
              errorWidget: (_, _, _) => fill ? fallback : const SizedBox.shrink(),
            ),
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
            // On a tablet or a phone on its side the banners still fill the row, but are no taller than part of the screen.
            final wide = constraints.maxWidth > 520;
            final room = constraints.maxWidth - 2 * QC.gutter;
            final screen = MediaQuery.sizeOf(context);
            bool counts(Offer o) => o.showCountdown && o.running && o.endsAt != null && o.endsAt!.isAfter(DateTime.now());
            double fullWidth(Offer o) {
              if (showsProducts(o)) return room * (offers.length == 1 ? 1 : 0.94);
              // A slim strip is narrow, unless it carries a sale-end bar, which needs the room.
              if (_offerCardHeight(o, room) == _slimHeight && !counts(o)) return 196;
              return room * (offers.length == 1 ? 1 : 0.86);
            }

            final widthOf = fullWidth;

            double heightAt(Offer o, double w) => (wide ? math.min(_offerCardHeight(o, w), math.max(screen.height * _wideBannerShare, 150)) : _offerCardHeight(o, w)) + (showsProducts(o) ? offerBlockExtra(o) : 0) + (counts(o) ? _countdownHeight : 0);

            /// One banner at a given width: its picture, any products and the sale countdown under it.
            Widget tileOf(int i, double width, double height) {
              final offer = offers[i];
              final card = Semantics(
                button: true,
                label: offer.titleIn(marathi),
                child: GestureDetector(
                  behavior: HitTestBehavior.opaque,
                  onTap: () => context.push('/offer/${offer.id}'),
                  child: Stack(children: [
                    Positioned.fill(child: _OfferCard(offer, i, slim: _offerCardHeight(offer, width) == _slimHeight)),
                    if (storeLabel(context, offer) case final label?) Positioned(top: 10, right: 10, child: StorePill(label)),
                  ]),
                ),
              );
              final body = showsProducts(offer) ? OfferBlock(offer, card: card) : card;
              return Align(
                alignment: Alignment.topLeft,
                child: SizedBox(
                  width: width,
                  height: height,
                  // The sale-end bar belongs to its own offer, so it sits under that offer only.
                  child: !counts(offer)
                      ? body
                      : Column(
                          children: [
                            Expanded(child: body),
                            SaleCountdown(key: ValueKey('sale-${offer.id}'), endsAt: offer.endsAt!, title: offer.titleIn(marathi), padding: const EdgeInsets.only(top: 6), onTap: () => context.push('/offer/${offer.id}')),
                          ],
                        ),
                ),
              );
            }

            // Any half banner switches to rows: a full banner has a row to itself, and two half banners next to each other share one.
            if (offers.any((o) => o.isHalf)) {
              final halfWidth = (room - 12) / 2;
              final rows = <Widget>[];
              var i = 0;
              while (i < offers.length) {
                final pair = offers[i].isHalf && i + 1 < offers.length && offers[i + 1].isHalf;
                final members = pair ? [i, i + 1] : [i];
                final width = pair ? halfWidth : room;
                final height = members.map((m) => heightAt(offers[m], width)).reduce(math.max);
                rows.add(Padding(
                  padding: EdgeInsets.fromLTRB(QC.gutter, rows.isEmpty ? 0 : 12, QC.gutter, 0),
                  child: SizedBox(
                    height: height,
                    child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      for (final (n, m) in members.indexed) ...[if (n > 0) const SizedBox(width: 12), tileOf(m, width, height)],
                    ]),
                  ),
                ));
                i += members.length;
              }
              return Column(children: rows);
            }

            double heightOf(Offer o) => heightAt(o, widthOf(o));

            return SizedBox(
              height: offers.map(heightOf).reduce((a, b) => a > b ? a : b),
              child: AutoRail(
                padding: QC.gutter,
                widths: [for (final o in offers) widthOf(o)],
                onShow: ref.read(frontOfferProvider.notifier).show,
                itemBuilder: (context, i) => tileOf(i, widthOf(offers[i]), heightOf(offers[i])),
              ),
            );
          },
        ),
      ],
    );
  }
}

/// An offer's banner: its festival card, its slim strip or its picture with the title on it.
/// "From Harbor Point" for an offer one store made, "From 3 stores" for two or three; null for an offer for the whole business or for more than three stores.
String? storeLabel(BuildContext context, Offer offer) {
  final stores = offer.stores.where((s) => s.name.isNotEmpty).toList();
  if (stores.isEmpty) return null;
  if (stores.length > 3) return null;
  if (stores.length == 1) return '${context.tr('From')} ${stores.single.name}';
  return context.tr('From {n} stores', {'n': '${stores.length}'});
}

class StorePill extends StatelessWidget {
  const StorePill(this.label, {super.key});
  final String label;
  @override
  Widget build(BuildContext context) => Container(
        constraints: const BoxConstraints(maxWidth: 220),
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
        decoration: BoxDecoration(color: Colors.black.withValues(alpha: .6), borderRadius: BorderRadius.circular(999)),
        child: Text(label, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(color: Colors.white, fontSize: 11, fontWeight: FontWeight.w700)),
      );
}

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
                                // A wide banner keeps the whole picture, with a blurred copy of it filling the sides.
                                if (size.maxWidth > 520 && offer.imageUrl != null)
                                  _WidePicture(offer.imageUrl!, height: size.maxHeight)
                                else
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

class _WidePicture extends StatelessWidget {
  const _WidePicture(this.url, {required this.height});
  final String url;
  final double height;

  @override
  Widget build(BuildContext context) => ClipRRect(
    borderRadius: BorderRadius.circular(QC.rBanner),
    child: Stack(
      fit: StackFit.expand,
      children: [
        ImageFiltered(
          imageFilter: ui.ImageFilter.blur(sigmaX: 24, sigmaY: 24, tileMode: TileMode.clamp),
          child: OfferImage(url, height: height, radius: 0),
        ),
        OfferImage(url, height: height, radius: 0, fit: BoxFit.contain, fill: false),
      ],
    ),
  );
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

/// What a sale-end bar adds under its offer: the bar and the gap above it.
const _countdownHeight = 6 + 56.0;

/// The height a chosen picture size gives at this width; null when there is no size or nothing to shape.
double? _shapedHeight(Offer o, double width) {
  final ratio = pictureRatio(o.pictureShape);
  final hasMedia = o.imageUrl != null || o.cardAnimation != null || o.festival?.imageUrl != null;
  return ratio == null || !hasMedia ? null : width / ratio;
}

/// The most of the screen's height a Home banner takes on a wide screen.
const _wideBannerShare = .35;

/// The most of the screen's height the popup's picture takes.
const _popupPictureShare = .5;

/// The popup's width: the screen's less its margins, at most a phone's width, and narrow enough for the picture to keep its shape.
double _popupWidth(Offer o, Size screen) => _fitWidth(o, math.min(screen.width - 48, 480.0), screen);

/// [width], less when the offer's picture would then be taller than its share of the screen (but not under 280).
double _fitWidth(Offer o, double width, Size screen) {
  final ratio = _shapedHeight(o, 1) == null ? null : 1 / _shapedHeight(o, 1)!;
  return ratio == null ? width : math.min(width, math.max(screen.height * _popupPictureShare * ratio, math.min(280.0, width)));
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
    final chosen = offer.cardColor;
    final line = offer.discountPercent > 0
        ? context.tr('{n}% off', {'n': '${offer.discountPercent}'})
        : offer.bodyIn(marathi);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      decoration: BoxDecoration(
        color: offer.cardColor ?? (dark ? context.pal.card : _tints[index % _tints.length]),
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
                    color: chosen == null ? context.pal.onCard : readableOn(chosen),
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
                      color: chosen == null ? context.pal.mutedOnCard : readableOn(chosen),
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

/// "Buy again": what the customer bought at this store before, newest first, to put back in the cart quickly, under the last order's
/// details. Hidden when there is nothing yet.
class BoughtBeforeRail extends ConsumerWidget {
  const BoughtBeforeRail({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final products = ref.watch(boughtBeforeProvider).value ?? const <Product>[];
    final last = ref.watch(ordersProvider).value?.firstOrNull;
    if (products.isEmpty) return const SizedBox.shrink();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(QC.gutter, 14, QC.gutter, 8),
          child: SectionHeader(
            context.tr('Buy again'),
            subtitle: last == null ? context.tr('From your past orders') : context.tr('Your last order · {n} items · ₹{amt}', {'n': '${last.itemCount}', 'amt': amount(last.total)}),
            action: last == null ? null : context.tr('View order'),
            onAction: last == null ? null : () => context.push('/order/${last.id}'),
          ),
        ),
        SizedBox(
          height: 190,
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
      // Never wider or taller than the screen holds: a tablet or a phone on its side gets a narrower popup.
      child: SizedBox(
        width: _popupWidth(next, MediaQuery.sizeOf(dialogContext)),
        child: SingleChildScrollView(child: Column(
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
                Builder(
                  builder: (_) {
                    final screen = MediaQuery.sizeOf(dialogContext);
                    final height = math.min(_shapedHeight(next, _popupWidth(next, screen)) ?? 190.0, screen.height * _popupPictureShare);
                    return SizedBox(height: height, child: Ribbon(next.ribbon, child: OfferMedia(next, showTitle: false, radius: 0, child: OfferImage(next.imageUrl, height: height, radius: 0))));
                  },
                ),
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
                          style: TextStyle(
                            color: dialogContext.pal.dark ? Pal.yellow : Pal.ink,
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
      )),
      ),
    ),
  );
  if (open == true && context.mounted) context.push('/offer/${next.id}');
}
