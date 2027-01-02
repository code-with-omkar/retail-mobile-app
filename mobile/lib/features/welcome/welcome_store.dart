import 'dart:convert';

import 'package:shared_preferences/shared_preferences.dart';

import '../../data/repositories/offers_repository.dart';

/// What the welcome screen needs to have on the phone before the app has asked the server for anything.
class WelcomeStore {
  const WelcomeStore(this._prefs);
  final SharedPreferences _prefs;

  static const _offerKey = 'welcome_offer';
  static const _seenKey = 'welcome_seen';

  /// Keeps the newest offer marked for the welcome screen from the offers just read, or forgets the kept one when there is none.
  Future<void> rememberOffer(List<Offer> offers) async {
    final chosen = offers.where((o) => o.showOnWelcome && o.source != null).firstOrNull;
    if (chosen == null) {
      await _prefs.remove(_offerKey);
    } else {
      await _prefs.setString(_offerKey, jsonEncode({'imageBase': chosen.imageBase, 'offer': chosen.source}));
    }
  }

  /// The kept offer while it has not ended at [now].
  Offer? offer(DateTime now) {
    try {
      final text = _prefs.getString(_offerKey);
      if (text == null) return null;
      final kept = jsonDecode(text) as Map<String, dynamic>;
      final offer = offerFromJson(kept['offer'] as Map<String, dynamic>, imageBase: kept['imageBase'] as String?);
      final ends = offer.endsAt;
      return ends != null && !ends.isAfter(now) ? null : offer;
    } catch (_) {
      return null;
    }
  }

  static String _day(DateTime now) => now.toIso8601String().substring(0, 10);

  /// Whether this one was already shown on this day.
  bool seen(String id, DateTime now) => (_prefs.getStringList(_seenKey) ?? const []).contains('${_day(now)}|$id');

  /// Remembers it was shown today (earlier days are forgotten).
  Future<void> markSeen(String id, DateTime now) async {
    final today = (_prefs.getStringList(_seenKey) ?? const <String>[]).where((e) => e.startsWith('${_day(now)}|'));
    await _prefs.setStringList(_seenKey, [...today, '${_day(now)}|$id']);
  }
}
