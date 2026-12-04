import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/core/legal.dart';
import 'package:quickcart_customer/core/theme.dart';
import 'package:quickcart_customer/features/ads/ad_banner.dart';

class _Opener implements UrlOpener {
  final opened = <Uri>[];

  @override
  Future<bool> open(Uri uri) async {
    opened.add(uri);
    return true;
  }
}

Future<_Opener> _pump(WidgetTester tester, LegalPages pages) async {
  final opener = _Opener();
  await tester.pumpWidget(ProviderScope(
    overrides: [legalPagesProvider.overrideWithValue(pages), urlOpenerProvider.overrideWithValue(opener)],
    child: MaterialApp(theme: QC.theme(Brightness.light), home: const Scaffold(body: LegalLinks())),
  ));
  return opener;
}

void main() {
  testWidgets('each page that is set opens outside the app', (tester) async {
    final opener = await _pump(tester, const LegalPages(terms: 'https://example.test/terms', privacy: 'https://example.test/privacy'));

    await tester.tap(find.text('Terms of Service'));
    await tester.tap(find.text('Privacy Policy'));

    expect(opener.opened.map((u) => u.path), ['/terms', '/privacy']);
  });

  testWidgets('nothing is shown for a page that is not set or not https', (tester) async {
    await _pump(tester, const LegalPages(privacy: 'http://example.test/privacy'));

    expect(find.byType(TextButton), findsNothing);
  });
}
