import 'dart:convert';
import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:quickcart_customer/features/festival/festival.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/data/repositories/ads_repository.dart';
import 'package:quickcart_customer/data/repositories/festival_repository.dart';
import 'package:quickcart_customer/data/repositories/offers_repository.dart';
import 'package:quickcart_customer/features/animation/animation_cache.dart';
import 'package:quickcart_customer/features/animation/media_slot.dart';
import 'package:shared_preferences/shared_preferences.dart';

final _png = base64Decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==');

class _Cache implements AnimationCache {
  _Cache(this.kept);
  final Uint8List? kept;
  @override
  Future<KeptMedia?> cached(String url) async => kept == null ? null : KeptMedia(kept!);
  @override
  Future<KeptMedia?> fetch(String url) async => kept == null ? null : KeptMedia(kept!);
}

Future<void> _pump(WidgetTester tester, {Uint8List? file, bool animations = true}) async {
  SharedPreferences.setMockInitialValues({});
  final prefs = await SharedPreferences.getInstance();
  await tester.pumpWidget(ProviderScope(
    overrides: [sharedPrefsProvider.overrideWithValue(prefs), festivalAnimationProvider.overrideWithValue(animations), animationCacheProvider.overrideWithValue(_Cache(file))],
    child: const MaterialApp(
      home: Scaffold(
        body: SizedBox(
          width: 300,
          height: 100,
          child: MediaSlot(
            FestivalAnimationFile('http://host/media/animations/a.png', Color(0xFF112233)),
            fallback: Text('the picture'),
            overlay: Text('the title'),
          ),
        ),
      ),
    ),
  ));
  await tester.pump();
  await tester.pump();
}

void main() {
  testWidgets('shows the picture until the file is on the phone, then plays it on its colour with the title over it', (tester) async {
    await _pump(tester, file: _png);

    expect(find.byKey(const Key('media-picture')), findsOneWidget);
    expect(find.text('the title'), findsOneWidget);
    expect(find.text('the picture'), findsNothing);
    final colour = tester.widget<ColoredBox>(find.descendant(of: find.byType(MediaSlot), matching: find.byType(ColoredBox)).first);
    expect(colour.color, const Color(0xFF112233));
  });

  testWidgets('keeps the ordinary picture when the file cannot be fetched, and when the customer switched animations off', (tester) async {
    await _pump(tester);
    expect(find.text('the picture'), findsOneWidget);
    expect(find.text('the title'), findsNothing);

    await _pump(tester, file: _png, animations: false);
    expect(find.text('the picture'), findsOneWidget);
    expect(find.byKey(const Key('media-picture')), findsNothing);
  });

  test('an ad and an offer read their animation, with the address made whole', () {
    final ad = AppAd.fromJson({'id': 'a1', 'placement': 'home', 'imageUrl': '/media/offers/x.jpg', 'animationUrl': '/media/animations/a.mp4', 'animationColor': '#FF0000'}, imageBase: 'http://host');
    final offer = offerFromJson({'id': 'o1', 'titleEn': 'Sale', 'cardAnimationUrl': '/media/animations/b.gif', 'cardAnimationColor': '#00FF00'}, imageBase: 'http://host');
    final plain = offerFromJson({'id': 'o2', 'titleEn': 'Sale'});

    expect((ad.animation!.url, ad.animation!.color), ('http://host/media/animations/a.mp4', const Color(0xFFFF0000)));
    expect((offer.cardAnimation!.url, offer.cardAnimation!.color), ('http://host/media/animations/b.gif', const Color(0xFF00FF00)));
    expect(plain.cardAnimation, isNull);
    expect(AppAd.fromJson({'id': 'a2', 'placement': 'home', 'imageUrl': 'x'}).animation, isNull);
  });
}
