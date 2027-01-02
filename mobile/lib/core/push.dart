import 'dart:async';
import 'dart:io';
import 'dart:ui' show Color;

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';

/// A push message: its words, and the order it is about (if any).
typedef PushNotice = ({String title, String body, String? orderId, String? offerId, String? imageUrl});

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
      final push = FirebasePush._();
      // The channel exists before the first message, so even that one pops up (Android uses the channel a message names).
      if (defaultTargetPlatform == TargetPlatform.android) unawaited(push._prepareTray().then((_) => push._createChannel()).catchError((_) => false));
      return push;
    } catch (e) {
      debugPrint('Push is off: Firebase is not set up ($e)');
      return const NoPush();
    }
  }

  FirebaseMessaging get _messaging => FirebaseMessaging.instance;

  static PushNotice _read(RemoteMessage m) => (title: m.notification?.title ?? '', body: m.notification?.body ?? '', orderId: m.data['orderId'] as String?, offerId: m.data['offerId'] as String?, imageUrl: m.notification?.android?.imageUrl ?? m.data['image'] as String?);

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

  /// The picture of a message, or null when there is none or it cannot be fetched quickly (the message is then shown without it).
  Future<ByteArrayAndroidBitmap?> _picture(String? url) async {
    if (url == null || url.isEmpty) return null;
    final client = HttpClient()..connectionTimeout = const Duration(seconds: 4);
    try {
      final request = await client.getUrl(Uri.parse(url)).timeout(const Duration(seconds: 4));
      final response = await request.close().timeout(const Duration(seconds: 6));
      if (response.statusCode != 200) return null;
      final bytes = await consolidateHttpClientResponseBytes(response).timeout(const Duration(seconds: 8));
      return bytes.isEmpty || bytes.length > 3 * 1024 * 1024 ? null : ByteArrayAndroidBitmap(bytes);
    } catch (_) {
      return null;
    } finally {
      client.close(force: true);
    }
  }

  Future<bool> _createChannel() async {
    final android = _tray.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
    await android?.createNotificationChannel(const AndroidNotificationChannel('updates', 'Order updates and offers', importance: Importance.high));
    return true;
  }

  Future<bool> _prepareTray() async {
    await _tray.initialize(
      settings: const InitializationSettings(android: AndroidInitializationSettings('ic_notification')),
      onDidReceiveNotificationResponse: (response) {
        final payload = response.payload ?? '';
        final offer = payload.startsWith('offer:') ? payload.substring(6) : null;
        _taps.add((title: '', body: '', orderId: payload.isEmpty || offer != null ? null : payload, offerId: offer, imageUrl: null));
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
      final picture = await _picture(notice.imageUrl);
      await _tray.show(
        id: ++_shown,
        title: notice.title,
        body: notice.body,
        notificationDetails: NotificationDetails(
          android: AndroidNotificationDetails(
            'updates',
            'Order updates and offers',
            importance: Importance.high,
            priority: Priority.high,
            icon: 'ic_notification',
            color: const Color(0xFFFFD400),
            // A long message opens out; a picture shows large.
            styleInformation: picture != null
                ? BigPictureStyleInformation(picture, contentTitle: notice.title, summaryText: notice.body, hideExpandedLargeIcon: true)
                : BigTextStyleInformation(notice.body),
          ),
        ),
        payload: notice.orderId ?? (notice.offerId == null ? null : 'offer:${notice.offerId}'),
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
