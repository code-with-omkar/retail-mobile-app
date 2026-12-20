import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'passwordless.dart';
import 'service.dart';

/// What went wrong, in words the partner can act on. [reason] is the server's short code (`WrongCode`, `Locked`) when it sent one.
class ApiError implements Exception {
  ApiError(this.message, {this.reason, this.status});
  final String message;
  final String? reason;
  final int? status;

  /// Heading and words for a request that failed, from what came back (nothing at all, or an error status).
  static String words(int? status, DioExceptionType type, Object? body) {
    final said = body is Map && body['message'] is String ? body['message'] as String : null;
    if (status == null) {
      return type == DioExceptionType.receiveTimeout || type == DioExceptionType.sendTimeout
          ? 'The server took too long to respond. Please try again.'
          : 'No internet connection. Check your network and try again.';
    }
    if (body is Map && body['reason'] == 'Maintenance') return said ?? 'We are doing some maintenance. Please try again shortly.';
    if (status == 502 || status == 503 || status == 504) return 'The service is unavailable right now. Please try again.';
    if (status >= 500) return 'Something went wrong on our side. Please try again.';
    if (said != null) return said;
    if (status == 403) return 'This account is not a delivery partner.';
    if (status == 404) return 'We could not find that. Please refresh the list.';
    return 'Something went wrong. Please try again.';
  }

  bool get isWrongCode => reason == 'WrongCode';
  bool get isLocked => reason == 'Locked';
  @override
  String toString() => message;
}

class Delivery {
  Delivery({
    required this.orderId,
    required this.number,
    required this.status,
    required this.storeName,
    required this.storePhone,
    required this.address,
    required this.latitude,
    required this.longitude,
    required this.receiverName,
    required this.receiverPhone,
    required this.payment,
    required this.total,
    required this.cashToCollect,
    required this.items,
    required this.deliveredAt,
    this.slotStart,
    this.slotEnd,
    this.placedAt,
  });

  final String orderId, number, storeName, address, payment;
  final String? storePhone, receiverName, receiverPhone;

  /// Ready (to pick up at the store), OutForDelivery or Delivered.
  final String status;
  final double latitude, longitude, total, cashToCollect;
  final List<String> items;
  final DateTime? deliveredAt;

  /// The window the customer chose for scheduled delivery (UTC); both null for an order wanted as soon as possible.
  final DateTime? slotStart, slotEnd;

  /// When the customer placed the order (UTC).
  final DateTime? placedAt;

  /// "14 Dec, 6:05 pm" in India time.
  String? placedText() {
    final at = placedAt;
    if (at == null) return null;
    final t = at.toUtc().add(const Duration(hours: 5, minutes: 30));
    const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
    final h = t.hour % 12 == 0 ? 12 : t.hour % 12;
    return '${t.day} ${months[t.month - 1]}, $h:${t.minute.toString().padLeft(2, '0')} ${t.hour < 12 ? 'am' : 'pm'}';
  }

  /// "Today, 2 pm - 3 pm" in India time, or null for an order wanted as soon as possible.
  String? windowText([DateTime? now]) {
    final start = slotStart, end = slotEnd;
    if (start == null || end == null) return null;
    const india = Duration(hours: 5, minutes: 30);
    final s = start.toUtc().add(india), e = end.toUtc().add(india), n = (now ?? DateTime.now()).toUtc().add(india);
    final days = DateTime.utc(s.year, s.month, s.day).difference(DateTime.utc(n.year, n.month, n.day)).inDays;
    const weekdays = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];
    const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
    String clock(DateTime t) {
      final h = t.hour % 12 == 0 ? 12 : t.hour % 12;
      return '$h${t.minute == 0 ? '' : ':${t.minute.toString().padLeft(2, '0')}'} ${t.hour < 12 ? 'am' : 'pm'}';
    }

    final day = days == 0 ? 'Today' : (days == 1 ? 'Tomorrow' : '${weekdays[s.weekday - 1]} ${s.day} ${months[s.month - 1]}');
    return '$day, ${clock(s)} - ${clock(e)}';
  }

  bool get isReady => status == 'Ready';
  bool get isOut => status == 'OutForDelivery';
  bool get isDone => status == 'Delivered';

  static const _names = ['Pending', 'Accepted', 'Preparing', 'Ready', 'Completed', 'Rejected', 'Confirmed', 'OutForDelivery', 'Delivered', 'Cancelled', 'AwaitingPayment'];

  factory Delivery.fromJson(Map<String, dynamic> j) {
    final raw = j['status'];
    return Delivery(
      orderId: j['orderId'] as String,
      number: j['orderNumber'] as String,
      status: raw is num ? _names[raw.toInt()] : '$raw',
      storeName: (j['storeName'] as String?) ?? '',
      storePhone: j['storePhone'] as String?,
      address: (j['deliveryAddress'] as String?) ?? '',
      latitude: (j['latitude'] as num?)?.toDouble() ?? 0,
      longitude: (j['longitude'] as num?)?.toDouble() ?? 0,
      receiverName: j['receiverName'] as String?,
      receiverPhone: j['receiverPhone'] as String?,
      payment: (j['paymentMethod'] as String?) ?? 'CashOnDelivery',
      total: (j['totalAmount'] as num?)?.toDouble() ?? 0,
      cashToCollect: (j['cashToCollect'] as num?)?.toDouble() ?? 0,
      items: [for (final i in (j['items'] as List? ?? const [])) '${(i as Map)['productNameSnapshot']}${(i['variantLabel'] as String?)?.isNotEmpty == true ? ' ${i['variantLabel']}' : ''} × ${i['quantity']}'],
      deliveredAt: j['deliveredAt'] == null ? null : DateTime.parse(j['deliveredAt'] as String).toLocal(),
      slotStart: j['deliverySlotStart'] == null ? null : DateTime.parse(j['deliverySlotStart'] as String).toUtc(),
      placedAt: j['createdAt'] == null ? null : DateTime.tryParse(j['createdAt'] as String),
      slotEnd: j['deliverySlotEnd'] == null ? null : DateTime.parse(j['deliverySlotEnd'] as String).toUtc(),
    );
  }
}

/// An order offered to this partner to accept or decline. The customer's address is shared only after accepting.
class JobOffer {
  JobOffer({required this.offerId, required this.orderId, required this.storeName, required this.storeAddress, required this.toStoreKm, required this.deliveryKm, required this.cashToCollect, required this.itemCount, required this.expiresAt, this.placedAt});

  final String offerId, orderId, storeName, storeAddress;
  final double toStoreKm, deliveryKm, cashToCollect;
  final int itemCount;
  final DateTime expiresAt;
  final DateTime? placedAt;

  /// Whole seconds left to answer; 0 when the time has run out.
  int secondsLeft([DateTime? now]) {
    final left = expiresAt.difference((now ?? DateTime.now()).toUtc()).inSeconds;
    return left < 0 ? 0 : left;
  }

  /// Trip in total: to the store, then to the customer.
  double get totalKm => toStoreKm + deliveryKm;

  factory JobOffer.fromJson(Map<String, dynamic> j) => JobOffer(
        offerId: j['offerId'] as String,
        orderId: j['orderId'] as String,
        storeName: (j['storeName'] as String?) ?? '',
        storeAddress: (j['storeAddress'] as String?) ?? '',
        toStoreKm: (j['partnerToStoreKm'] as num?)?.toDouble() ?? 0,
        deliveryKm: (j['storeToCustomerKm'] as num?)?.toDouble() ?? 0,
        cashToCollect: (j['cashToCollect'] as num?)?.toDouble() ?? 0,
        itemCount: (j['itemCount'] as num?)?.toInt() ?? 0,
        expiresAt: DateTime.parse(j['expiresAt'] as String).toUtc(),
        placedAt: j['placedAt'] == null ? null : DateTime.tryParse(j['placedAt'] as String),
      );
}

abstract class DeliveryApi {
  Future<bool> restore();
  Future<String> signIn(String username, String password);
  Future<void> signOut();
  Future<List<Delivery>> mine();
  Future<Delivery> pickUp(String orderId);

  /// Whether the partner is on duty (offered nearby orders). Going on duty needs the phone's position.
  Future<bool> onDuty();
  Future<bool> setDuty(bool onDuty, {double? latitude, double? longitude});

  /// The phone's position while on duty, so the nearest partner is the one asked.
  Future<void> sendDutyLocation(double latitude, double longitude);

  /// Orders offered to this partner now, and the answer to them. Accepting an order someone else already took fails.
  Future<List<JobOffer>> offers();
  Future<void> acceptOffer(String offerId);
  Future<void> declineOffer(String offerId);

  /// Tells the server where the partner is while an order is out for delivery (the customer sees distance and ETA only).
  Future<void> shareLocation(String orderId, double latitude, double longitude);
  Future<Delivery> deliver(String orderId, {required String otp, required double cash});

  /// The order could not be handed over: it goes back to the store with the reason.
  Future<void> reportFailed(String orderId, {required String reason, String? note});

  /// Where to send this partner's push messages, and taking that back at sign-out.
  Future<void> registerDevice(String pushToken);
  Future<void> removeDevice(String pushToken);

  /// True while the signed-in partner still has the temporary password they were given.
  bool get mustChangePassword;
  Future<void> changePassword(String current, String next);

  /// Emails a code when there is such an account; the answer is the same either way.
  Future<void> forgotPassword(String email);
  Future<void> resetPassword(String email, String code, String next);
}

/// Keeps the refresh token between launches.
abstract class TokenStore {
  Future<String?> read();
  Future<void> write(String? token);
}

class SecureTokenStore implements TokenStore {
  static const _key = 'refresh_token';
  final _storage = const FlutterSecureStorage();
  @override
  Future<String?> read() => _storage.read(key: _key);
  @override
  Future<void> write(String? token) => token == null ? _storage.delete(key: _key) : _storage.write(key: _key, value: token);
}

class HttpDeliveryApi implements DeliveryApi, PasswordlessApi {
  HttpDeliveryApi({required String baseUrl, required this.tokens, Dio? dio}) : _dio = dio ?? Dio(BaseOptions(baseUrl: baseUrl, connectTimeout: const Duration(seconds: 10), receiveTimeout: const Duration(seconds: 20)));

  final Dio _dio;
  final TokenStore tokens;
  String? _access;
  bool _mustChange = false;

  /// Marks a stored token from a sign-in by code or Google: there is no password to change then.
  static const _noPassword = 'nopw:';
  bool _passwordless = false;

  @override
  bool get mustChangePassword => _mustChange;

  /// Counts the answers that said the server is in maintenance, so the app can show it.
  final maintenanceSeen = ValueNotifier<int>(0);

  /// Whether the server is in maintenance and whether this version is still good.
  Future<AppStatus?> appStatus() async {
    final r = await _dio.get<dynamic>('/api/app-status', queryParameters: {'app': 'delivery'});
    return AppStatus.fromJson((r.data as Map)['data'] as Map<String, dynamic>);
  }

  Never _fail(DioException e) {
    final body = e.response?.data;
    final message = ApiError.words(e.response?.statusCode, e.type, body);
    if (body is Map && body['reason'] == 'Maintenance') maintenanceSeen.value++;
    throw ApiError(message, reason: body is Map ? body['reason'] as String? : null, status: e.response?.statusCode);
  }

  Future<String> _adopt(Response<dynamic> r) async {
    final data = (r.data as Map)['data'] as Map;
    final roles = ((data['user'] as Map)['roles'] as List?)?.cast<String>() ?? const [];
    if (!roles.contains('DeliveryPartner')) {
      throw ApiError('This account is not a delivery partner.');
    }

    _access = data['accessToken'] as String;
    _mustChange = !_passwordless && (data['user'] as Map)['mustChangePassword'] == true;
    await tokens.write('${_passwordless ? _noPassword : ''}${data['refreshToken']}');
    return (data['user'] as Map)['displayName'] as String;
  }

  /// The stored refresh token without its mark.
  Future<String?> _token() async {
    final stored = await tokens.read();
    if (stored == null) return null;
    _passwordless = stored.startsWith(_noPassword);
    return _passwordless ? stored.substring(_noPassword.length) : stored;
  }

  Future<bool> _refresh() async {
    final token = await _token();
    if (token == null) return false;
    try {
      await _adopt(await _dio.post('/api/auth/refresh', data: {'refreshToken': token}));
      return true;
    } catch (_) {
      await tokens.write(null);
      _access = null;
      return false;
    }
  }

  @override
  Future<bool> restore() => _refresh();

  @override
  Future<String> signIn(String username, String password) async {
    _passwordless = false;
    try {
      return await _adopt(await _dio.post('/api/auth/login', data: {'username': username.trim(), 'password': password}));
    } on DioException catch (e) {
      if (e.response?.statusCode == 401) throw ApiError('Wrong username or password.');
      _fail(e);
    }
  }

  Future<String> _signInWithout(String path, Map<String, Object?> body) async {
    _passwordless = true;
    try {
      return await _adopt(await _dio.post(path, data: body));
    } on DioException catch (e) {
      _fail(e);
    }
  }

  @override
  Future<SignInOptions> signInOptions() async => SignInOptions.fromJson(((await _dio.get<dynamic>('/api/auth/options')).data as Map)['data'] as Map<String, dynamic>);

  @override
  Future<String> signInWithGoogle(String idToken) => _signInWithout('/api/auth/delivery/google', {'idToken': idToken});

  @override
  Future<void> requestCode(String phone) => _open('/api/auth/otp/request', {'phone': phone});

  @override
  Future<String> signInWithCode(String phone, String code) => _signInWithout('/api/auth/delivery/otp/verify', {'phone': phone, 'code': code});

  @override
  Future<String> signInWithWidgetToken(String phone, String accessToken) => _signInWithout('/api/auth/delivery/otp/widget', {'phone': phone, 'accessToken': accessToken});

  @override
  Future<void> signOut() async {
    final token = await _token();
    try {
      if (token != null && _access != null) {
        await _dio.post('/api/auth/logout', data: {'refreshToken': token}, options: Options(headers: {'Authorization': 'Bearer $_access'}));
      }
    } catch (_) {
      // Signing out always works on this phone.
    }

    _access = null;
    await tokens.write(null);
  }

  Future<Response<dynamic>> _send(String method, String path, {Object? body}) async {
    for (var attempt = 0; ; attempt++) {
      try {
        return await _dio.request(path, data: body, options: Options(method: method, headers: {'Authorization': 'Bearer $_access'}));
      } on DioException catch (e) {
        if (e.response?.statusCode == 401 && attempt == 0 && await _refresh()) continue;
        _fail(e);
      }
    }
  }

  @override
  Future<List<Delivery>> mine() async {
    final r = await _send('GET', '/api/delivery/mine');
    return [for (final j in (r.data as Map)['data'] as List) Delivery.fromJson(j as Map<String, dynamic>)];
  }

  @override
  Future<bool> onDuty() async => (((await _send('GET', '/api/delivery/duty')).data as Map)['data'] as Map)['onDuty'] == true;

  @override
  Future<bool> setDuty(bool onDuty, {double? latitude, double? longitude}) async =>
      (((await _send('PUT', '/api/delivery/duty', body: {'onDuty': onDuty, 'latitude': latitude, 'longitude': longitude})).data as Map)['data'] as Map)['onDuty'] == true;

  @override
  Future<void> sendDutyLocation(double latitude, double longitude) async {
    await _send('PUT', '/api/delivery/duty/location', body: {'latitude': latitude, 'longitude': longitude});
  }

  @override
  Future<List<JobOffer>> offers() async => [for (final j in ((await _send('GET', '/api/delivery/offers')).data as Map)['data'] as List) JobOffer.fromJson(j as Map<String, dynamic>)];

  @override
  Future<void> acceptOffer(String offerId) async {
    await _send('POST', '/api/delivery/offers/$offerId/accept');
  }

  @override
  Future<void> declineOffer(String offerId) async {
    await _send('POST', '/api/delivery/offers/$offerId/decline');
  }

  @override
  Future<void> shareLocation(String orderId, double latitude, double longitude) async {
    await _send('PUT', '/api/delivery/$orderId/location', body: {'latitude': latitude, 'longitude': longitude});
  }

  @override
  Future<Delivery> pickUp(String orderId) async => Delivery.fromJson(((await _send('POST', '/api/delivery/$orderId/pickup')).data as Map)['data'] as Map<String, dynamic>);

  @override
  Future<Delivery> deliver(String orderId, {required String otp, required double cash}) async =>
      Delivery.fromJson(((await _send('POST', '/api/delivery/$orderId/deliver', body: {'otp': otp, 'cashCollected': cash})).data as Map)['data'] as Map<String, dynamic>);

  @override
  Future<void> reportFailed(String orderId, {required String reason, String? note}) async {
    await _send('POST', '/api/delivery/$orderId/failed', body: {'reason': reason, 'note': note});
  }

  @override
  Future<void> registerDevice(String pushToken) async {
    await _send('PUT', '/api/devices', body: {'token': pushToken, 'app': 'Delivery'});
  }

  @override
  Future<void> removeDevice(String pushToken) async {
    await _send('POST', '/api/devices/remove', body: {'token': pushToken});
  }

  @override
  Future<void> changePassword(String current, String next) async {
    await _send('POST', '/api/auth/change-password', body: {'currentPassword': current, 'newPassword': next, 'refreshToken': await _token()});
    // A new token, without the mark that asked for the change.
    if (!await _refresh()) throw ApiError('Password saved. Sign in again.');
  }

  Future<void> _open(String path, Map<String, Object?> body) async {
    try {
      await _dio.post(path, data: body);
    } on DioException catch (e) {
      _fail(e);
    }
  }

  @override
  Future<void> forgotPassword(String email) => _open('/api/auth/forgot-password', {'email': email.trim()});

  @override
  Future<void> resetPassword(String email, String code, String next) => _open('/api/auth/reset-password', {'email': email.trim(), 'code': code.trim(), 'newPassword': next});
}

