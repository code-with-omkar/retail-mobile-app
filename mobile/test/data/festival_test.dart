import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/app.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/riverpod_config.dart';
import 'package:quickcart_customer/data/models.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/repositories/festival_repository.dart';
import 'package:quickcart_customer/data/session_store.dart';
import 'package:quickcart_customer/features/festival/festival.dart';
import 'package:quickcart_customer/features/festival/festival_widgets.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../support/auth_fakes.dart';

Map<String, dynamic> _entry(String id, String name, String mr, String start, String end, {String effect = 'sparkles', String? motif = 'diwali', String? greeting, String? greetingMr, String? image}) => {
      'id': id, 'nameEnglish': name, 'nameMarathi': mr, 'startDate': start, 'endDate': end, 'backgroundColor': '#4A0E2E', 'textColor': '#FFFFFF', 'accentColor': '#FFC94D',
      'effect': effect, 'motif': motif, 'greetingEnglish': greeting, 'greetingMarathi': greetingMr, 'lineEnglish': 'Fresh groceries for your festive table', 'imageUrl': image,
    };

final _calendar = [
  _entry('diwali', 'Diwali', 'दिवाळी', '2026-11-01', '2026-11-12', greeting: 'Happy Diwali!', greetingMr: 'दिवाळीच्या हार्दिक शुभेच्छा!'),
  _entry('christmas', 'Christmas', 'नाताळ', '2026-12-20', '2026-12-26', effect: 'confetti', motif: 'christmas'),
  _entry('padwa', 'Gudi Padwa', 'गुढीपाडवा', '2027-04-07', '2027-04-07', effect: 'petals', motif: null),
  _entry('quiet', 'Quiet Day', 'शांत दिवस', '2027-05-01', '2027-05-01', effect: 'none', motif: null),
];

/// What the server would answer on [today]. Set [offline] to make it unreachable.
class _FakeFestivals implements FestivalRepository {
  _FakeFestivals(this.today);
  final DateTime today;
  var offline = false;

  @override
  String? get imageBase => 'http://host';

  @override
  Future<Map<String, dynamic>> calendar(String storeId) async {
    if (offline) throw Exception('offline');
    final day = today.toIso8601String().substring(0, 10);
    bool on(Map<String, dynamic> f) => (f['startDate'] as String).compareTo(day) <= 0 && day.compareTo(f['endDate'] as String) <= 0;
    return {
      'today': day,
      'current': _calendar.where(on).firstOrNull,
      'upcoming': [for (final f in _calendar) if ((f['startDate'] as String).compareTo(day) > 0) f],
    };
  }
}

Future<ProviderContainer> _open(
  WidgetTester tester, {
  required DateTime today,
  Map<String, Object> prefs = const {},
  bool reduceMotion = false,
  FestivalRepository? festivals,
}) async {
  SharedPreferences.setMockInitialValues(prefs);
  final sp = await SharedPreferences.getInstance();
  tester.view.physicalSize = const Size(390 * 3, 1800 * 3);
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  if (reduceMotion) {
    tester.platformDispatcher.accessibilityFeaturesTestValue = const FakeAccessibilityFeatures(disableAnimations: true);
    addTearDown(tester.platformDispatcher.clearAccessibilityFeaturesTestValue);
  }
  final auth = AuthHarness();
  await tester.pumpWidget(ProviderScope(retry: noAutomaticRetry, overrides: [
    sharedPrefsProvider.overrideWithValue(sp),
    sessionStoreProvider.overrideWithValue(MemorySessionStore()),
    authRepositoryProvider.overrideWithValue(auth.repo),
    festivalClockProvider.overrideWithValue(() => today),
    selectedStoreProvider.overrideWith((ref) async => const NearestStore(id: 's1', name: 'Harbor Point', distanceKm: 1, estimatedMinutes: 10)),
    festivalRepositoryProvider.overrideWithValue(festivals ?? _FakeFestivals(today)),
    appConfigProvider.overrideWithValue(const AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://test.invalid', useSeedData: true)),
  ], child: const QuickCartApp()));
  await tester.pump(const Duration(milliseconds: 600));
  await tester.pump(const Duration(milliseconds: 100)); // the calendar has arrived: draw it
  return ProviderScope.containerOf(tester.element(find.byType(QuickCartApp)));
}

/// Time passes, then one more frame so the fade-out starts, and the time it takes to finish.
Future<void> _pastTheFalling(WidgetTester tester, int seconds) async {
  await tester.pump(Duration(seconds: seconds));
  await tester.pump();
  await tester.pump(const Duration(seconds: 2));
}

void main() {
  group('the calendar', () {
    test('reads the server answer, skipping entries it cannot use', () {
      final calendar = FestivalCalendar.read({'today': '2026-11-05', 'current': _entry('a', 'A', 'अ', '2026-11-01', '2026-11-12', image: '/media/offers/a.jpg'), 'upcoming': [{'id': 'broken'}, _calendar[1]]}, DateTime(2026, 11, 5), imageBase: 'http://host')!;

      expect(calendar.festivals.map((f) => f.id), ['a', 'christmas']);
      expect(calendar.festivals.first.imageUrl, 'http://host/media/offers/a.jpg');
      expect(calendar.festivals.last.particle, FestivalParticle.confetti);
      expect(FestivalCalendar.read(const {}, DateTime(2026)), isNull);
    });

    test('a festival is on from its first day to its last, at any time of day', () {
      final festivals = [Festival.fromJson(_calendar[0])!];

      expect(festivalOn(DateTime(2026, 10, 31, 23, 59), festivals), isNull);
      expect(festivalOn(DateTime(2026, 11, 1), festivals)?.id, 'diwali');
      expect(festivalOn(DateTime(2026, 11, 12, 23, 59), festivals)?.id, 'diwali');
      expect(festivalOn(DateTime(2026, 11, 13), festivals), isNull);
    });

    test('today is the server day moved on by the days that passed on the phone', () {
      final preview = FestivalCalendar(serverDay: DateTime(2026, 12, 22), receivedOn: DateTime(2026, 11, 30, 23, 50));

      expect(preview.today(DateTime(2026, 11, 30, 23, 55)), DateTime(2026, 12, 22));
      expect(preview.today(DateTime(2026, 12, 2, 0, 5)), DateTime(2026, 12, 24));
      expect(const FestivalCalendar().today(DateTime(2026, 6, 1)), DateTime(2026, 6, 1));
    });

    test('words fall back to the name and to English', () {
      final festival = Festival.fromJson(_calendar[1])!;

      expect(festival.titleIn(false), 'Christmas');
      expect(festival.titleIn(true), 'नाताळ');
      expect(festival.lineIn(true), 'Fresh groceries for your festive table');
    });

    testWidgets('the last calendar is kept for when the server cannot be reached', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8));
      final kept = (await SharedPreferences.getInstance()).getString('festival_calendar')!;
      await tester.pumpWidget(const SizedBox());

      await _open(tester, today: DateTime(2026, 11, 9), prefs: {'festival_calendar': kept}, festivals: _FakeFestivals(DateTime(2026, 11, 9))..offline = true);

      expect(find.text('Happy Diwali!'), findsOneWidget);
    });

    testWidgets('a kept festival ends on its day even without a connection', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8));
      final kept = (await SharedPreferences.getInstance()).getString('festival_calendar')!;
      await tester.pumpWidget(const SizedBox());

      await _open(tester, today: DateTime(2026, 11, 13), prefs: {'festival_calendar': kept}, festivals: _FakeFestivals(DateTime(2026, 11, 13))..offline = true);

      expect(find.text('Happy Diwali!'), findsNothing);
    });
  });

  group('on Home', () {
    testWidgets('during a festival the banner greets the customer and sparkles fall', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8));

      expect(find.text('Happy Diwali!'), findsOneWidget);
      expect(find.text('Fresh groceries for your festive table'), findsOneWidget);
      expect(find.byType(FestivalParticles), findsOneWidget);
      expect(find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)), findsWidgets);
    });

    testWidgets('outside a festival there is no banner and nothing is drawn', (tester) async {
      await _open(tester, today: DateTime(2026, 9, 1));

      expect(find.text('Happy Diwali!'), findsNothing);
      expect(find.text('Fresh groceries for your festive table'), findsNothing);
      expect(find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)), findsNothing);
    });

    testWidgets('the animation never takes a tap: the screen below still works', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8));

      await tester.tap(find.byTooltip('Categories'));
      await tester.pump(const Duration(milliseconds: 500));

      expect(find.text('Dairy'), findsWidgets); // the Categories tab opened: its rail lists the categories
    });

    testWidgets('searching hides the banner so results are not pushed down', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8));
      expect(find.text('Happy Diwali!'), findsOneWidget);

      await tester.enterText(find.byType(TextField).first, 'onion');
      await tester.pump(const Duration(milliseconds: 600));

      expect(find.text('Happy Diwali!'), findsNothing);
    });

    testWidgets('in Marathi the greeting is in Marathi', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8), prefs: {'language': 'mr'});

      expect(find.text('दिवाळीच्या हार्दिक शुभेच्छा!'), findsOneWidget);
    });

    testWidgets('the phone set to reduce motion: the banner stays, the falling stops', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8), reduceMotion: true);

      expect(find.text('Happy Diwali!'), findsOneWidget);
      expect(find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)), findsNothing);
    });

    testWidgets('the customer switched it off: the banner stays, the falling stops', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8), prefs: {'festival_animation': false});

      expect(find.text('Happy Diwali!'), findsOneWidget);
      expect(find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)), findsNothing);
    });

    testWidgets('the falling lasts 30 seconds, fades out, and then nothing is drawn and the screen goes quiet; the banner stays', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8));
      bool falling() => find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)).evaluate().isNotEmpty;
      expect(falling(), isTrue);

      await tester.pump(const Duration(seconds: 28));
      expect(falling(), isTrue, reason: 'still within the 30 seconds');

      await tester.pump(const Duration(seconds: 3)); // 31 s: the fade has begun
      await tester.pump(const Duration(seconds: 2)); // and finished

      expect(falling(), isFalse);
      expect(find.text('Happy Diwali!'), findsOneWidget);
      await tester.pumpAndSettle(); // nothing animates any more, so this settles
    });

    testWidgets('switching it off and on again in Profile gives it another 30 seconds', (tester) async {
      final container = await _open(tester, today: DateTime(2026, 11, 8));
      await _pastTheFalling(tester, 40);
      bool falling() => find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)).evaluate().isNotEmpty;
      expect(falling(), isFalse);

      container.read(festivalAnimationProvider.notifier).set(false);
      await tester.pump(const Duration(milliseconds: 300));
      container.read(festivalAnimationProvider.notifier).set(true);
      await tester.pump(const Duration(milliseconds: 300));

      expect(falling(), isTrue);
      await _pastTheFalling(tester, 35);
      expect(falling(), isFalse);
    });

    testWidgets('the count starts when Home shows it, and is shared: leaving Home and coming back does not restart it', (tester) async {
      await _open(tester, today: DateTime(2026, 11, 8));
      await tester.pump(const Duration(seconds: 20));
      await tester.tap(find.byTooltip('Categories'));
      await tester.pump(const Duration(milliseconds: 500));
      await tester.tap(find.byTooltip('Home'));
      await tester.pump(const Duration(milliseconds: 500));
      await tester.pump(const Duration(seconds: 12));
      await tester.pump(const Duration(seconds: 2));

      expect(find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)), findsNothing);
    });

    testWidgets('each festival draws its own kind of piece without errors', (tester) async {
      for (final day in [DateTime(2026, 11, 8), DateTime(2026, 12, 25), DateTime(2027, 4, 7), DateTime(2027, 5, 1)]) {
        await _open(tester, today: day);
        await tester.pump(const Duration(seconds: 3));
        expect(tester.takeException(), isNull, reason: '$day');
        await tester.pumpWidget(const SizedBox());
      }
    });
  });

  group('the switch in Profile', () {
    testWidgets('turning it off stops the falling at once and is remembered; turning it on brings it back', (tester) async {
      final container = await _open(tester, today: DateTime(2026, 11, 8));
      await tester.tap(find.byTooltip('Profile'));
      await tester.pump(const Duration(milliseconds: 500));
      await tester.ensureVisible(find.text('Festival animations'));
      await tester.pump(const Duration(milliseconds: 300));

      await tester.tap(find.text('Festival animations'));
      await tester.pump(const Duration(milliseconds: 300));

      expect(container.read(festivalAnimationProvider), isFalse);
      expect((await SharedPreferences.getInstance()).getBool('festival_animation'), isFalse);
      await tester.tap(find.byTooltip('Home'));
      await tester.pump(const Duration(milliseconds: 500));
      expect(find.descendant(of: find.byType(FestivalParticles), matching: find.byType(CustomPaint)), findsNothing);
      expect(find.text('Happy Diwali!'), findsOneWidget);

      await tester.tap(find.byTooltip('Profile'));
      await tester.pump(const Duration(milliseconds: 500));
      await tester.ensureVisible(find.text('Festival animations'));
      await tester.pump(const Duration(milliseconds: 300));
      await tester.tap(find.text('Festival animations'));
      await tester.pump(const Duration(milliseconds: 300));

      expect(container.read(festivalAnimationProvider), isTrue);
    });
  });
}
