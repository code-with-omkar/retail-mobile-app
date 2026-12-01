import 'dart:async';
import 'dart:convert';

import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/prefs.dart';
import '../../data/providers.dart';
import '../../data/repositories/festival_repository.dart';
import '../animation/animation_cache.dart';

export '../../data/repositories/festival_repository.dart' show Festival, FestivalAnimationFile, FestivalParticle, readableOn;

/// The festival on [day], or null outside every festival.
Festival? festivalOn(DateTime day, List<Festival> calendar) {
  for (final f in calendar) {
    if (f.includes(day)) return f;
  }
  return null;
}

/// Where "now" comes from for festivals. The test setup (`test/flutter_test_config.dart`) fixes it, so tests do not depend on the date.
DateTime Function() festivalNow = DateTime.now;

/// Where "now" comes from; tests replace it.
final festivalClockProvider = Provider<DateTime Function()>(
  (ref) => festivalNow,
);

/// The festivals known to the app, and the day the server counted with when it sent them.
@immutable
class FestivalCalendar {
  const FestivalCalendar({this.festivals = const [], this.serverDay, this.receivedOn});

  final List<Festival> festivals;
  final DateTime? serverDay, receivedOn;

  /// Today for the festivals: the server's day, moved on by the days that passed on the phone since it was received. (They are the same
  /// date, except when the server is set to preview another day for testing.)
  DateTime today(DateTime now) {
    final server = serverDay, received = receivedOn;
    if (server == null || received == null) return now;
    final passed = DateTime.utc(now.year, now.month, now.day).difference(DateTime.utc(received.year, received.month, received.day)).inDays;
    return DateTime(server.year, server.month, server.day + passed);
  }

  /// Reads a server answer; null when it holds no calendar.
  static FestivalCalendar? read(Map<String, dynamic> data, DateTime receivedOn, {String? imageBase}) {
    final day = DateTime.tryParse('${data['today'] ?? ''}');
    if (day == null) return null;
    final entries = [data['current'], ...(data['upcoming'] is List ? data['upcoming'] as List : const [])];
    return FestivalCalendar(
      festivals: [for (final entry in entries) ?Festival.fromJson(entry, imageBase: imageBase)],
      serverDay: day,
      receivedOn: receivedOn,
    );
  }
}

/// The selected store's festivals. The last answer is kept on the phone and used at once, and when the server cannot be reached; a newer one
/// is asked for when the store changes and when the app comes back to the front.
class FestivalCalendarNotifier extends Notifier<FestivalCalendar> {
  static const _key = 'festival_calendar';

  @override
  FestivalCalendar build() {
    final storeId = ref.watch(selectedStoreProvider.select((s) => s.value?.id));
    final saved = _saved(storeId);
    if (storeId != null) {
      final resumed = AppLifecycleListener(onResume: () => unawaited(_fetch(storeId)));
      ref.onDispose(resumed.dispose);
      Future.microtask(() => _fetch(storeId));
    }
    return saved;
  }

  /// What was kept for this store. Before the store is known (a launch without a connection) the last one kept is used.
  FestivalCalendar _saved(String? storeId) {
    try {
      final text = ref.read(sharedPrefsProvider).getString(_key);
      if (text == null) return const FestivalCalendar();
      final kept = jsonDecode(text) as Map<String, dynamic>;
      if (storeId != null && kept['store'] != storeId) return const FestivalCalendar();
      return FestivalCalendar.read(kept['data'] as Map<String, dynamic>, DateTime.parse(kept['receivedOn'] as String),
              imageBase: ref.read(festivalRepositoryProvider).imageBase) ??
          const FestivalCalendar();
    } catch (_) {
      return const FestivalCalendar();
    }
  }

  Future<void> _fetch(String storeId) async {
    if (!ref.mounted) return;
    try {
      final repository = ref.read(festivalRepositoryProvider);
      final data = await repository.calendar(storeId);
      if (!ref.mounted) return;
      final now = ref.read(festivalClockProvider)();
      final fresh = FestivalCalendar.read(data, now, imageBase: repository.imageBase);
      if (fresh == null) return;
      state = fresh;
      // The welcome screen plays only what is already on the phone.
      for (final festival in fresh.festivals) {
        final file = festival.welcomeAnimation;
        if (festival.showOnWelcome && file != null && festival.includes(fresh.today(now))) unawaited(ref.read(animationCacheProvider).fetch(file.url));
      }
      await ref.read(sharedPrefsProvider).setString(_key, jsonEncode({'store': storeId, 'receivedOn': now.toIso8601String(), 'data': data}));
    } catch (_) {
      // Keep what is already shown.
    }
  }
}

final festivalCalendarProvider = NotifierProvider<FestivalCalendarNotifier, FestivalCalendar>(FestivalCalendarNotifier.new);

/// Today's festival, or null.
final activeFestivalProvider = Provider<Festival?>((ref) {
  final calendar = ref.watch(festivalCalendarProvider);
  return festivalOn(calendar.today(ref.watch(festivalClockProvider)()), calendar.festivals);
});

/// The customer's choice to see festival animations (a switch in Profile). The greeting banner stays either way; only motion stops.
class FestivalAnimationNotifier extends Notifier<bool> {
  static const _key = 'festival_animation';

  @override
  bool build() => ref.read(sharedPrefsProvider).getBool(_key) ?? true;

  void set(bool on) {
    state = on;
    ref.read(sharedPrefsProvider).setBool(_key, on);
    // Turning it back on is asking to see it: the 30 seconds start again.
    if (on) ref.read(festivalMotionProvider.notifier).replay();
  }
}

final festivalAnimationProvider =
    NotifierProvider<FestivalAnimationNotifier, bool>(
      FestivalAnimationNotifier.new,
    );

/// How long the falling and the breathing last, counted from when Home first shows them since the app was opened.
/// After that only the greeting banner stays. Tests change it with [festivalMotionDurationProvider].
const festivalMotionDuration = Duration(seconds: 30);

final festivalMotionDurationProvider = Provider<Duration>(
  (ref) => festivalMotionDuration,
);

/// True while the festival motion is still within its 30 seconds. It starts counting the first time it is read, which is when a festival
/// is on and Home shows the banner.
class FestivalMotionNotifier extends Notifier<bool> {
  Timer? _timer;

  @override
  bool build() {
    ref.onDispose(() => _timer?.cancel());
    _start();
    return true;
  }

  void _start() {
    _timer?.cancel();
    _timer = Timer(ref.read(festivalMotionDurationProvider), () {
      if (ref.mounted) state = false;
    });
  }

  /// Another 30 seconds (the customer switched the animation back on).
  void replay() {
    state = true;
    _start();
  }
}

final festivalMotionProvider = NotifierProvider<FestivalMotionNotifier, bool>(
  FestivalMotionNotifier.new,
);
