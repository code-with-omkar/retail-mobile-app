import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:lucide_icons_flutter/lucide_icons.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import 'cart_controller.dart';

/// A slim bar at the foot of a page: how many items are in the cart and what they come to, with a way to open it. Nothing when the cart is empty.
class CartStrip extends ConsumerWidget {
  const CartStrip({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final totals = ref.watch(cartTotalsProvider);
    if (totals.isEmpty) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.fromLTRB(QC.gutter, 4, QC.gutter, 0),
      child: Semantics(
        button: true,
        label: context.tr('View cart'),
        child: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: () => context.push('/cart'),
          child: Container(
            key: const Key('cart-strip'),
            height: 48,
            padding: const EdgeInsets.symmetric(horizontal: 18),
            decoration: BoxDecoration(
              color: Pal.ink,
              borderRadius: BorderRadius.circular(QC.rPill),
            ),
            child: Row(
              children: [
                Flexible(
                  child: Text(
                    '${context.tr(totals.count == 1 ? '{n} item' : '{n} items', {'n': '${totals.count}'})} · ${rupees(totals.subtotal)}',
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.w800,
                      fontSize: 14,
                    ),
                  ),
                ),
                const Spacer(),
                Text(
                  context.tr('View cart'),
                  style: const TextStyle(
                    color: Pal.yellow,
                    fontWeight: FontWeight.w800,
                    fontSize: 14,
                  ),
                ),
                const Icon(
                  LucideIcons.chevronRight,
                  color: Pal.yellow,
                  size: 20,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
