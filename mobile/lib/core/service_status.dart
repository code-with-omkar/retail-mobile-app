import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// This build's version. Keep it the same as `version:` in pubspec.yaml (a test checks it).
const appVersion = '1.0.0';

/// Compares versions such as "1.2.0": below zero when [a] is older than [b]. Anything after "+" is ignored.
int compareVersions(String a, String b) {
  List<int> parts(String v) => [for (final p in v.split('+').first.split('.')) int.tryParse(p.trim()) ?? 0];
  final x = parts(a), y = parts(b);
  for (var i = 0; i < 3; i++) {
    final d = (i < x.length ? x[i] : 0) - (i < y.length ? y[i] : 0);
    if (d != 0) return d;
  }
  return 0;
}

/// The server's answer to "are you in maintenance, and is this version still good".
class AppStatus {
  const AppStatus({this.maintenance = false, this.message, this.minVersion, this.latestVersion, this.storeUrl});
  final bool maintenance;
  final String? message, minVersion, latestVersion, storeUrl;

  bool updateRequired([String version = appVersion]) => minVersion != null && compareVersions(version, minVersion!) < 0;
  bool updateAvailable([String version = appVersion]) => latestVersion != null && compareVersions(version, latestVersion!) < 0;

  factory AppStatus.fromJson(Map<String, dynamic> j) => AppStatus(
    maintenance: j['maintenance'] == true,
    message: j['message'] as String?,
    minVersion: j['minVersion'] as String?,
    latestVersion: j['latestVersion'] as String?,
    storeUrl: j['storeUrl'] as String?,
  );
}

/// What the requests the app makes say about the connection and the server.
class ServiceHealth extends ChangeNotifier {
  bool _offline = false;
  String? _maintenance;

  /// The last request could not reach the server at all.
  bool get offline => _offline;

  /// The server's words while it is in maintenance, otherwise null.
  String? get maintenance => _maintenance;

  void unreachable() => _set(true, _maintenance);
  void reached() => _set(false, null);
  void inMaintenance(String message) => _set(false, message);

  void _set(bool offline, String? maintenance) {
    if (offline == _offline && maintenance == _maintenance) return;
    _offline = offline;
    _maintenance = maintenance;
    notifyListeners();
  }
}

final serviceHealthProvider = Provider<ServiceHealth>((ref) {
  final health = ServiceHealth();
  ref.onDispose(health.dispose);
  return health;
});

/// Asks the server for its status. Null means it was not asked (tests and demo data); main() puts the real question in.
final appStatusSourceProvider = Provider<Future<AppStatus?> Function()>((ref) => () async => null);
