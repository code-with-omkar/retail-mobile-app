import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:quickcart_customer/core/config/app_config.dart';
import 'package:quickcart_customer/core/prefs.dart';
import 'package:quickcart_customer/core/push.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/session_store.dart';
import 'package:quickcart_customer/features/notifications/push_registration.dart';

import '../support/fake_adapter.dart';

class FakePush implements PushClient {
  FakePush({this.available = true});
  @override
  final bool available;
  final arriving = StreamController<PushNotice>.broadcast();
  var deleted = 0;
  @override
  Future<bool> show(PushNotice notice) async => false;

  @override
  Future<String?> token() async => 'phone-1';
  @override
  Stream<String> get tokenChanges => const Stream.empty();
  @override
  Stream<PushNotice> get arrivals => arriving.stream;
  @override
  Stream<PushNotice> get taps => const Stream.empty();
  @override
  Future<PushNotice?> openedBy() async => null;
  @override
  Future<void> deleteToken() async => deleted++;
}

late SharedPreferences _prefs;

ProviderContainer _container(FakeAdapter adapter, FakePush push, {bool seed = false}) {
  final container = ProviderContainer(overrides: [
    appConfigProvider.overrideWithValue(AppConfig(env: AppEnv.dev, apiBaseUrl: 'http://api.test', useSeedData: seed)),
    httpClientAdapterProvider.overrideWithValue(adapter),
    sessionStoreProvider.overrideWithValue(MemorySessionStore()),
    pushClientProvider.overrideWithValue(push),
    sharedPrefsProvider.overrideWithValue(_prefs),
  ]);
  addTearDown(container.dispose);
  return container;
}

void main() {
  setUp(() async {
    SharedPreferences.setMockInitialValues({});
    _prefs = await SharedPreferences.getInstance();
  });

  test('registers this phone with the language, and takes it back at sign-out', () async {
    final adapter = FakeAdapter()
      ..replyJson({'success': true})
      ..replyJson({'success': true});
    final push = FakePush();
    final registration = _container(adapter, push).read(pushRegistrationProvider);

    await registration.register('mr');
    await registration.forget();

    expect(adapter.requests.map((r) => '${r.method} ${r.path}'), ['PUT /api/devices', 'POST /api/devices/remove']);
    expect(adapter.requests.first.data, {'token': 'phone-1', 'app': 'Customer', 'language': 'mr'});
    expect(adapter.requests.last.data, {'token': 'phone-1'});
    expect(push.deleted, 1);
  });

  test('a server that refuses never breaks sign-in or sign-out', () async {
    final adapter = FakeAdapter()
      ..replyJson({'success': false, 'message': 'no'}, status: 400)
      ..replyJson({'success': false, 'message': 'no'}, status: 400);
    final push = FakePush();
    final registration = _container(adapter, push).read(pushRegistrationProvider);

    await registration.register('en');
    await registration.forget();

    expect(push.deleted, 1);
  });

  test('without push set up, or with offline demo data, nothing is sent', () async {
    for (final (available, seed) in [(false, false), (true, true)]) {
      final adapter = FakeAdapter();
      final registration = _container(adapter, FakePush(available: available), seed: seed).read(pushRegistrationProvider);

      await registration.register('en');
      await registration.forget();

      expect(adapter.requests, isEmpty);
    }
  });
}
