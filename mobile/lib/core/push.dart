import 'dart:async';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';

/// A push message: its words, and the order it is about (if any).
typedef PushNotice = ({String title, String body, String? orderId});

/// The phone's push service. [NoPush] stands in wherever Firebase is not set up, and in tests.
abstract class PushClient {
  bool get available;

  /// Asks for permission to show notifications (the phone remembers the answer) and returns this phone's push address.
  Future<String?> token();
  Stream<String> get tokenChanges;

  /// Messages arriving while the app is open: the phone shows nothing for these, so the app does.
  Stream<PushNotice> get arrivals;

  /// Puts a message that arrived while the app is open in the phone's notification tray.
  /// False when it could not (notifications switched off), so the app says it on screen instead.
  Future<bool> show(PushNotice notice);

  /// Taps on a notification while the app was running.
  Stream<PushNotice> get taps;

  /// The notification whose tap started the app, if one did.
  Future<PushNotice?> openedBy();

  /// Makes the current address useless, so a signed-out phone receives nothing more.
  Future<void> deleteToken();
}

class NoPush implements PushClient {
  const NoPush();
  @override
  bool get available => false;
  @override
  Future<String?> token() async => null;
  @override
  Stream<String> get tokenChanges => const Stream.empty();
  @override
  Stream<PushNotice> get arrivals => const Stream.empty();
  @override
  Future<bool> show(PushNotice notice) async => false;
  @override
  Stream<PushNotice> get taps => const Stream.empty();
  @override
  Future<PushNotice?> openedBy() async => null;
  @override
  Future<void> deleteToken() async {}
}

class FirebasePush implements PushClient {
  FirebasePush._() {
    FirebaseMessaging.onMessageOpenedApp.listen((m) => _taps.add(_read(m)));
  }

  final _taps = StreamController<PushNotice>.broadcast();
  final _tray = FlutterLocalNotificationsPlugin();
  Future<bool>? _trayReady;
  var _shown = 0;

  /// Push is on only when the app was built with android/app/google-services.json; otherwise this answers [NoPush] and the app runs as usual.
  static Future<PushClient> start() async {
    if (kIsWeb) return const NoPush();
    try {
      await Firebase.initializeApp();
      return FirebasePush._();
    } catch (e) {
      debugPrint('Push is off: Firebase is not set up ($e)');
      return const NoPush();
    }
  }

  FirebaseMessaging get _messaging => FirebaseMessaging.instance;

  static PushNotice _read(RemoteMessage m) => (title: m.notification?.title ?? '', body: m.notification?.body ?? '', orderId: m.data['orderId'] as String?);

  @override
  bool get available => true;

  @override
  Future<String?> token() async {
    await _messaging.requestPermission();
    return _messaging.getToken();
  }

  @override
  Stream<String> get tokenChanges => _messaging.onTokenRefresh;
  @override
  Stream<PushNotice> get arrivals => FirebaseMessaging.onMessage.where((m) => m.notification != null).map(_read);
  @override
  Stream<PushNotice> get taps => _taps.stream;

  Future<bool> _prepareTray() async {
    await _tray.initialize(
      settings: const InitializationSettings(android: AndroidInitializationSettings('ic_notification')),
      onDidReceiveNotificationResponse: (response) {
        final order = response.payload ?? '';
        _taps.add((title: '', body: '', orderId: order.isEmpty ? null : order));
      },
    );
    return true;
  }

  @override
  Future<bool> show(PushNotice notice) async {
    if (defaultTargetPlatform != TargetPlatform.android) return false;
    try {
      await (_trayReady ??= _prepareTray());
      final android = _tray.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
      if (await android?.areNotificationsEnabled() != true) return false;
      await _tray.show(
        id: ++_shown,
        title: notice.title,
        body: notice.body,
        notificationDetails: const NotificationDetails(
          android: AndroidNotificationDetails('updates', 'Order updates and offers', importance: Importance.high, priority: Priority.high),
        ),
        payload: notice.orderId,
      );
      return true;
    } catch (e) {
      debugPrint('Could not show the notification ($e)');
      _trayReady = null;
      return false;
    }
  }

  @override
  Future<PushNotice?> openedBy() async {
    final message = await _messaging.getInitialMessage();
    return message == null ? null : _read(message);
  }

  @override
  Future<void> deleteToken() => _messaging.deleteToken();
}
