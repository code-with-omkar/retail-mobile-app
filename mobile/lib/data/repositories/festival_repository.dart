import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../dto/catalog_dto.dart';

/// What falls over the Home screen during a festival.
enum FestivalParticle {
  /// Small golden four-point sparkles (lamps and lights).
  sparkle,

  /// Marigold petals.
  petal,

  /// Small coloured paper pieces.
  confetti,
}

/// A festival as the business set it up in the portal, between [start] and [end] (both days included).
@immutable
class Festival {
  const Festival({
    required this.id,
    required this.name,
    required this.nameMr,
    required this.start,
    required this.end,
    required this.background,
    required this.textColor,
    required this.accent,
    this.greeting,
    this.greetingMr,
    this.line,
    this.lineMr,
    this.motif,
    this.particle,
    this.imageUrl,
    this.showOnWelcome = false,
    this.welcomeAnimation,
    this.headerAnimation,
  });

  final String id, name, nameMr;
  final String? greeting, greetingMr, line, lineMr;
  final DateTime start, end;
  final Color background, textColor, accent;

  /// One of the app's drawings (diwali, christmas, ...), or null for none.
  final String? motif;

  /// What falls over Home, or null for nothing.
  final FestivalParticle? particle;

  /// A banner picture, already a full link; it replaces the drawing.
  final String? imageUrl;

  /// The app opens with a welcome screen while this festival runs.
  final bool showOnWelcome;

  /// Lottie animations for the welcome screen and the top of Home.
  final FestivalAnimationFile? welcomeAnimation, headerAnimation;

  /// This festival on another background, with words that can be read on it.
  Festival painted(Color color) => Festival(
        id: id, name: name, nameMr: nameMr, start: start, end: end, background: color, textColor: readableOn(color), accent: accent,
        greeting: greeting, greetingMr: greetingMr, line: line, lineMr: lineMr, motif: motif, particle: particle, imageUrl: imageUrl,
        showOnWelcome: showOnWelcome, welcomeAnimation: welcomeAnimation, headerAnimation: headerAnimation,
      );

  bool includes(DateTime day) {
    final d = DateTime(day.year, day.month, day.day);
    return !d.isBefore(start) && !d.isAfter(end);
  }

  /// The greeting in the reader's language; without one, the name.
  String titleIn(bool marathi) => marathi ? _first(greetingMr, nameMr) : _first(greeting, name);

  /// The short line in the reader's language (English when there is no Marathi one), or null.
  String? lineIn(bool marathi) {
    final text = marathi ? _first(lineMr, line ?? '') : line ?? '';
    return text.isEmpty ? null : text;
  }

  static String _first(String? preferred, String otherwise) => preferred == null || preferred.isEmpty ? otherwise : preferred;

  /// Null when the entry cannot be used, so one bad entry never hides the others.
  static Festival? fromJson(Object? json, {String? imageBase}) {
    if (json is! Map) return null;
    String? text(String key) => json[key] is String && (json[key] as String).isNotEmpty ? json[key] as String : null;
    final id = text('id'), name = text('nameEnglish');
    final start = DateTime.tryParse(text('startDate') ?? ''), end = DateTime.tryParse(text('endDate') ?? '');
    final background = hexColor(text('backgroundColor')), ink = hexColor(text('textColor')), accent = hexColor(text('accentColor'));
    if (id == null || name == null || start == null || end == null || background == null || ink == null || accent == null) return null;
    var image = text('imageUrl');
    if (image != null && image.startsWith('/') && imageBase != null) image = '$imageBase$image';
    return Festival(
      id: id,
      name: name,
      nameMr: text('nameMarathi') ?? name,
      greeting: text('greetingEnglish'),
      greetingMr: text('greetingMarathi'),
      line: text('lineEnglish'),
      lineMr: text('lineMarathi'),
      start: start,
      end: end,
      background: background,
      textColor: ink,
      accent: accent,
      motif: text('motif'),
      particle: switch (text('effect')) {
        'petals' => FestivalParticle.petal,
        'sparkles' => FestivalParticle.sparkle,
        'confetti' => FestivalParticle.confetti,
        _ => null,
      },
      imageUrl: image,
      showOnWelcome: json['showOnWelcome'] == true,
      welcomeAnimation: FestivalAnimationFile.read(json, 'welcome', imageBase: imageBase),
      headerAnimation: FestivalAnimationFile.read(json, 'header', imageBase: imageBase),
    );
  }
}

/// A Lottie animation: where it is, and the colour painted around it.
@immutable
class FestivalAnimationFile {
  const FestivalAnimationFile(this.url, this.color);
  final String url;
  final Color? color;

  /// Reads `<place>AnimationUrl` and `<place>AnimationColor`; null without a file.
  static FestivalAnimationFile? read(Map<dynamic, dynamic> json, String place, {String? imageBase}) =>
      readKeys(json, '${place}AnimationUrl', '${place}AnimationColor', imageBase: imageBase);

  /// The same, for any pair of keys (an ad has plain `animationUrl`).
  static FestivalAnimationFile? readKeys(Map<dynamic, dynamic> json, String urlKey, String colorKey, {String? imageBase}) {
    var url = json[urlKey];
    if (url is! String || url.isEmpty) return null;
    if (url.startsWith('/') && imageBase != null) url = '$imageBase$url';
    final color = json[colorKey];
    return FestivalAnimationFile(url, hexColor(color is String ? color : null));
  }
}

/// Dark or white words, whichever reads better on [background].
Color readableOn(Color background) => background.computeLuminance() > .4 ? const Color(0xFF141118) : Colors.white;

/// `#RRGGBB` as a colour, or null.
Color? hexColor(String? value) {
  if (value == null || !RegExp(r'^#[0-9A-Fa-f]{6}$').hasMatch(value)) return null;
  return Color(0xFF000000 | int.parse(value.substring(1), radix: 16));
}

/// The festivals of a store: today's (if any) and the ones coming soon.
abstract class FestivalRepository {
  /// The server's answer as it came, so it can be kept on the phone for a poor connection.
  Future<Map<String, dynamic>> calendar(String storeId);

  /// The start of picture links.
  String? get imageBase;
}

class ApiFestivalRepository implements FestivalRepository {
  ApiFestivalRepository(this._api);
  final ApiClient _api;

  @override
  String? get imageBase => _api.baseUrl;

  @override
  Future<Map<String, dynamic>> calendar(String storeId) => _api.get('/api/offers/festivals', query: {'storeId': storeId}, parse: asObject);
}

/// Offline demo data has no festivals.
class LocalFestivalRepository implements FestivalRepository {
  @override
  String? get imageBase => null;

  @override
  Future<Map<String, dynamic>> calendar(String storeId) async => const {};
}
