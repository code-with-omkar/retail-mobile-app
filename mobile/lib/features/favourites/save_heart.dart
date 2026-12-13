import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../auth/auth_controller.dart';
import '../auth/auth_widgets.dart';
import 'favourites_controller.dart';

/// A small heart on a product's picture: tap to save the product for later, tap again to remove it. A guest is taken to sign in first; the
/// heart changes at once and goes back with a message if the server refuses.
class SaveHeart extends ConsumerWidget {
  const SaveHeart(this.productId, {super.key, this.name = ''});
  final String productId;
  final String name;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final saved = ref.watch(favouritesProvider.select((state) => state.has(productId)));
    return Semantics(
      button: true,
      toggled: saved,
      label: context.tr(saved ? 'Remove {name} from saved items' : 'Save {name} for later', {'name': name}),
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () async {
          if (!ref.read(authProvider).isSignedIn) {
            context.push(withNext('/welcome', '/product/$productId'));
            return;
          }
          final ok = await ref.read(favouritesProvider.notifier).toggle(productId);
          if (!ok && context.mounted) {
            ScaffoldMessenger.of(context)
              ..hideCurrentSnackBar()
              ..showSnackBar(SnackBar(content: Text(context.tr('Could not update your saved items. Please try again.'))));
          }
        },
        // 44 to tap, 28 drawn.
        child: SizedBox(
          width: 44,
          height: 44,
          child: Center(
            child: Container(
              width: 28,
              height: 28,
              decoration: const BoxDecoration(color: Color(0xE6FFFFFF), shape: BoxShape.circle),
              child: Icon(saved ? Icons.favorite_rounded : Icons.favorite_border_rounded, size: 17, color: Pal.pink),
            ),
          ),
        ),
      ),
    );
  }
}
