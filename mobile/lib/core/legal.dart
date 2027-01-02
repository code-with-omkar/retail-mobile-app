import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../features/ads/ad_banner.dart' show urlOpenerProvider;
import 'l10n.dart';
import 'theme.dart';

/// The published Terms and Privacy Policy pages, set when the app is built: `--dart-define=TERMS_URL=https://…`
/// and `--dart-define=PRIVACY_URL=https://…`. A link that is not set, or is not https, is not shown.
class LegalPages {
  const LegalPages({this.terms = '', this.privacy = ''});
  final String terms, privacy;

  static Uri? _web(String address) {
    final uri = Uri.tryParse(address.trim());
    return uri != null && uri.scheme == 'https' && uri.host.isNotEmpty ? uri : null;
  }

  /// Name and address of each page that can be opened.
  List<(String, Uri)> get links => [
    if (_web(terms) case final uri?) ('Terms of Service', uri),
    if (_web(privacy) case final uri?) ('Privacy Policy', uri),
  ];
}

final legalPagesProvider = Provider<LegalPages>(
  (_) => const LegalPages(terms: String.fromEnvironment('TERMS_URL'), privacy: String.fromEnvironment('PRIVACY_URL')),
);

/// The links side by side, for the sign-up screen.
class LegalLinks extends ConsumerWidget {
  const LegalLinks({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final links = ref.watch(legalPagesProvider).links;
    if (links.isEmpty) return const SizedBox.shrink();
    return Wrap(
      alignment: WrapAlignment.center,
      spacing: 8,
      children: [
        for (final (name, uri) in links)
          TextButton(
            onPressed: () => ref.read(urlOpenerProvider).open(uri),
            child: Text(context.tr(name), style: TextStyle(color: context.pal.onGround, fontSize: 13, decoration: TextDecoration.underline)),
          ),
      ],
    );
  }
}
