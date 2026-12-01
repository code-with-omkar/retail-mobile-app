import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/core/l10n.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/push.dart';
import 'package:quickcart_customer/core/theme.dart';
import 'package:quickcart_customer/data/repositories/offers_repository.dart';
import 'package:quickcart_customer/features/festival/festival.dart';
import 'package:quickcart_customer/features/notifications/push_registration.dart';
import 'package:quickcart_customer/features/welcome/welcome_screen.dart';
import 'package:quickcart_customer/features/welcome/welcome_store.dart';
import 'package:shared_preferences/shared_preferences.dart';

final _now = DateTime(2026, 12, 22, 9);

Festival _festival({bool welcome = true}) => Festival.fromJson({
      'id': 'f1', 'nameEnglish': 'Christmas', 'nameMarathi': 'नाताळ', 'greetingEnglish': 'Merry Christmas!', 'startDate': '2026-12-20', 'endDate': '2026-12-26',
      'backgroundColor': '#B71C1C', 'textColor': '#FFFFFF', 'accentColor': '#FFD400', 'motif': 'christmas', 'effect': 'confetti', 'showOnWelcome': welcome,
    })!;

Offer _offer({bool welcome = true, String ends = '2026-12-31T00:00:00Z'}) => offerFromJson({
      'id': 'o1', 'titleEn': 'Winter sale', 'discountPercent': 20, 'endsAt': ends, 'productIds': <String>[], 'showOnWelcome': welcome,
    });

class _Tapped extends NoPush {
  const _Tapped();
  @override
  Future<PushNotice?> openedBy() async => (title: 't', body: 'b', orderId: 'x');
}

late SharedPreferences _prefs;
final _opened = <String>[];

Future<void> _start(WidgetTester tester, {Festival? festival, PushClient push = const NoPush(), bool everyTime = false, Future<void>? visible}) async {
  await tester.pumpWidget(const SizedBox());
  await tester.pumpWidget(ProviderScope(
    overrides: [
      sharedPrefsProvider.overrideWithValue(_prefs),
      activeFestivalProvider.overrideWithValue(festival),
      festivalClockProvider.overrideWithValue(() => _now),
      pushClientProvider.overrideWithValue(push),
      welcomeEveryTimeProvider.overrideWithValue(everyTime),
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
