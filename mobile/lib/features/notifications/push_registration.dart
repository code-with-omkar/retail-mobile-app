import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/push.dart';
import '../../data/providers.dart';

/// Replaced in `main` with the phone's own push service.
final pushClientProvider = Provider<PushClient>((ref) => const NoPush());

/// Tells the server where to send this customer's push messages, and takes that back at sign-out. Never gets in the customer's way:
/// a failure only means no push until the next try.
class PushRegistration {
  PushRegistration(this._ref);
  final Ref _ref;
  String? _token;

  PushClient get _client => _ref.read(pushClientProvider);
  bool get _on => _client.available && !_ref.read(appConfigProvider).useSeedData;

  /// For the signed-in customer; messages are written in [language].
  Future<void> register(String language) async {
    if (!_on) return;
    try {
      final token = await _client.token();
      if (token == null) return;
      _token = token;
      await _ref.read(apiClientProvider).put('/api/devices', body: {'token': token, 'app': 'Customer', 'language': language}, parse: (_) {});
    } catch (e) {
      debugPrint('Push registration failed: $e');
    }
  }

  /// Called while still signed in, just before signing out.
  Future<void> forget() async {
    if (!_on) return;
    try {
      final token = _token ?? await _client.token();
      if (token != null) {
        await _ref.read(apiClientProvider).post('/api/devices/remove', body: {'token': token}, parse: (_) {}).timeout(const Duration(seconds: 5));
      }
    } catch (e) {
      debugPrint('Removing the push address failed: $e');
    }
    await drop();
  }

  /// The session is already gone: only the phone's side can be cleared.
  Future<void> drop() async {
    _token = null;
    if (!_client.available) return;
    try {
      await _client.deleteToken();
    } catch (e) {
      debugPrint('Dropping the push address failed: $e');
    }
  }
}

final pushRegistrationProvider = Provider<PushRegistration>(PushRegistration.new);
