import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/core/l10n.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/push.dart';
import 'package:quickcart_customer/core/theme.dart';
import 'package:quickcart_customer/data/repositories/offers_repository.dart';
import 'package:quickcart_customer/features/animation/animation_cache.dart';
import 'package:quickcart_customer/features/festival/festival.dart';
import 'package:quickcart_customer/features/notifications/push_registration.dart';
import 'package:quickcart_customer/features/welcome/welcome_screen.dart';
import 'package:quickcart_customer/features/welcome/welcome_store.dart';
import 'package:shared_preferences/shared_preferences.dart';

final _now = DateTime(2026, 12, 22, 9);

Festival _festival({bool welcome = true, bool animated = false}) => Festival.fromJson({
      if (animated) 'welcomeAnimationUrl': '/media/animations/a.json',
      if (animated) 'welcomeAnimationColor': '#FFEEDD',
      'id': 'f1', 'nameEnglish': 'Christmas', 'nameMarathi': 'नाताळ', 'greetingEnglish': 'Merry Christmas!', 'startDate': '2026-12-20', 'endDate': '2026-12-26',
      'backgroundColor': '#B71C1C', 'textColor': '#FFFFFF', 'accentColor': '#FFD400', 'motif': 'christmas', 'effect': 'confetti', 'showOnWelcome': welcome,
    }, imageBase: 'http://host')!;

Offer _offer({bool welcome = true, String ends = '2026-12-31T00:00:00Z'}) => offerFromJson({
      'id': 'o1', 'titleEn': 'Winter sale', 'discountPercent': 20, 'endsAt': ends, 'productIds': <String>[], 'showOnWelcome': welcome,
    });

/// A tiny five-second animation.
final _lottie = Uint8List.fromList(utf8.encode('{"v":"5.7.0","w":100,"h":100,"fr":30,"ip":0,"op":150,"layers":[{"ty":1,"ip":0,"op":150,"st":0,"sw":100,"sh":100,"sc":"#ff0000","ks":{}}]}'));

class _Cache implements AnimationCache {
  _Cache({this.kept});
  final Uint8List? kept;
  final asked = <String>[];

  @override
  Future<KeptMedia?> cached(String url) async {
    asked.add(url);
    return kept == null ? null : KeptMedia(kept!);
  }

  @override
  Future<KeptMedia?> fetch(String url) async => kept == null ? null : KeptMedia(kept!);
}

class _Tapped extends NoPush {
  const _Tapped();
  @override
  Future<PushNotice?> openedBy() async => (title: 't', body: 'b', orderId: 'x', offerId: null, imageUrl: null);
}

late SharedPreferences _prefs;
final _opened = <String>[];

Future<void> _start(WidgetTester tester, {Festival? festival, PushClient push = const NoPush(), bool everyTime = false, Future<void>? visible, AnimationCache? cache, bool animations = true}) async {
  await tester.pumpWidget(const SizedBox());
  await tester.pumpWidget(ProviderScope(
    overrides: [
      sharedPrefsProvider.overrideWithValue(_prefs),
      festivalAnimationProvider.overrideWithValue(animations),
      activeFestivalProvider.overrideWithValue(festival),
      festivalClockProvider.overrideWithValue(() => _now),
      pushClientProvider.overrideWithValue(push),
      welcomeEveryTimeProvider.overrideWithValue(everyTime),
      animationCacheProvider.overrideWithValue(cache ?? _Cache()),
      welcomeVisibleProvider.overrideWithValue(() => visible ?? Future<void>.value()),
    ],
    child: MaterialApp(
      theme: QC.theme(Brightness.light),
      locale: const Locale('en'),
      supportedLocales: AppStrings.supported,
      localizationsDelegates: const [AppStrings.delegate, GlobalMaterialLocalizations.delegate, GlobalWidgetsLocalizations.delegate, GlobalCupertinoLocalizations.delegate],
      home: WelcomeGate(onOpenOffer: _opened.add, child: const Scaffold(body: Text('home'))),
    ),
  ));
  await tester.pump();
  await tester.pump(const Duration(milliseconds: 500));
  await tester.pump(const Duration(milliseconds: 500));
}

final _welcome = find.byKey(const Key('welcome'));

void main() {
  setUp(() async {
    SharedPreferences.setMockInitialValues({});
    _prefs = await SharedPreferences.getInstance();
    _opened.clear();
  });

  testWidgets('a marked festival is welcomed, closes by itself, and only once a day', (tester) async {
    await _start(tester, festival: _festival());
    expect(_welcome, findsOneWidget);
    expect(find.text('Merry Christmas!'), findsOneWidget);

    await tester.pump(welcomeDuration);
    await tester.pump();
    expect(_welcome, findsNothing);

    await _start(tester, festival: _festival());
    expect(_welcome, findsNothing);
  });

  testWidgets('the testing setting shows it at every start', (tester) async {
    for (var start = 0; start < 2; start++) {
      await _start(tester, festival: _festival(), everyTime: true);
      expect(_welcome, findsOneWidget);
      await tester.pump(welcomeDuration);
    }
  });

  testWidgets('a slow start does not use up the time: the countdown begins when it can be seen', (tester) async {
    final onScreen = Completer<void>();
    await _start(tester, festival: _festival(), visible: onScreen.future);
    await tester.pump(const Duration(seconds: 10));
    expect(_welcome, findsOneWidget);

    onScreen.complete();
    await tester.pump();
    await tester.pump(welcomeDuration - const Duration(milliseconds: 100));
    expect(_welcome, findsOneWidget);
    await tester.pump(const Duration(milliseconds: 200));
    await tester.pump();
    expect(_welcome, findsNothing);
  });

  testWidgets('a kept picture, GIF or video file is shown on its own colour too', (tester) async {
    // 1 x 1 transparent PNG.
    final png = base64Decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==');
    await _start(tester, festival: Festival.fromJson({
      'id': 'f1', 'nameEnglish': 'Christmas', 'nameMarathi': 'नाताळ', 'startDate': '2026-12-20', 'endDate': '2026-12-26', 'backgroundColor': '#B71C1C', 'textColor': '#FFFFFF',
      'accentColor': '#FFD400', 'showOnWelcome': true, 'welcomeAnimationUrl': '/media/animations/a.png', 'welcomeAnimationColor': '#112233',
    }, imageBase: 'http://host'), cache: _Cache(kept: png));

    expect(find.byKey(const Key('media-picture')), findsOneWidget);
    expect(find.text('Christmas'), findsOneWidget);
    final box = tester.widget<DecoratedBox>(find.descendant(of: _welcome, matching: find.byType(DecoratedBox)).first);
    expect((box.decoration as BoxDecoration).color, const Color(0xFF112233));
    expect(tester.widget<Text>(find.text('Christmas')).style!.color, Colors.white, reason: 'white words on a dark colour');
  });

  testWidgets('a kept animation plays on its own colour, for as long as it lasts', (tester) async {
    final cache = _Cache(kept: _lottie);
    await _start(tester, festival: _festival(animated: true), cache: cache);

    expect(cache.asked, ['http://host/media/animations/a.json']);
    expect(find.byKey(const Key('welcome-animation')), findsOneWidget);
    final box = tester.widget<DecoratedBox>(find.descendant(of: _welcome, matching: find.byType(DecoratedBox)).first);
    expect((box.decoration as BoxDecoration).color, const Color(0xFFFFEEDD));
    expect(tester.widget<Text>(find.text('Merry Christmas!')).style!.color, const Color(0xFF141118), reason: 'dark words on a light colour');

    await tester.pump(const Duration(seconds: 3));
    expect(_welcome, findsOneWidget);
    await tester.pump(const Duration(seconds: 2));
    await tester.pump();
    expect(_welcome, findsNothing);
  });

  testWidgets('without the file on the phone, or with animations off, the ordinary welcome shows', (tester) async {
    await _start(tester, festival: _festival(animated: true), everyTime: true);
    expect(_welcome, findsOneWidget);
    expect(find.byKey(const Key('welcome-animation')), findsNothing);
    await tester.pump(welcomeDuration);

    final cache = _Cache(kept: _lottie);
    await _start(tester, festival: _festival(animated: true), cache: cache, animations: false, everyTime: true);
    expect(find.byKey(const Key('welcome-animation')), findsNothing);
    expect(cache.asked, isEmpty);
    await tester.pump(welcomeDuration);
  });

  testWidgets('Skip closes it', (tester) async {
    await _start(tester, festival: _festival());

    await tester.tap(find.byKey(const Key('welcome-skip')));
    await tester.pump();

    expect(_welcome, findsNothing);
    expect(find.text('home'), findsOneWidget);
  });

  testWidgets('without a marked festival the kept offer is shown and can be opened', (tester) async {
    await WelcomeStore(_prefs).rememberOffer([_offer()]);
    await _start(tester, festival: _festival(welcome: false));
    expect(find.text('Winter sale'), findsOneWidget);
    expect(find.text('20% OFF'), findsOneWidget);
    expect(find.textContaining('FEATURED OFFER'), findsOneWidget);
    expect(find.byKey(const Key('welcome-progress')), findsOneWidget);

    await tester.tap(find.byKey(const Key('welcome-action')));
    await tester.pump();

    expect(_opened, ['o1']);
    expect(_welcome, findsNothing);
  });

  testWidgets('nothing marked, an ended offer or a notification tap: straight to the app', (tester) async {
    await _start(tester, festival: _festival(welcome: false));
    expect(_welcome, findsNothing);

    await WelcomeStore(_prefs).rememberOffer([_offer(ends: '2026-12-01T00:00:00Z')]);
    await _start(tester);
    expect(_welcome, findsNothing);

    await _start(tester, festival: _festival(), push: const _Tapped());
    expect(_welcome, findsNothing);
    expect(WelcomeStore(_prefs).seen('festival:f1', _now), isFalse, reason: 'it was not shown');
  });

  test('the kept offer is forgotten when none is marked any more', () async {
    final store = WelcomeStore(_prefs);
    await store.rememberOffer([_offer(welcome: false), _offer()]);
    expect(store.offer(_now)?.id, 'o1');

    await store.rememberOffer([_offer(welcome: false)]);

    expect(store.offer(_now), isNull);
  });
}
