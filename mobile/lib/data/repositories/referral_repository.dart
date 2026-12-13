import '../api/api_client.dart';

/// One of the customer's referral coupons. [status] is Available, Used or Expired; [reason] is Welcome (for entering a friend's code) or
/// Friend (a friend's first order was delivered).
class ReferralCoupon {
  const ReferralCoupon({required this.code, required this.amount, required this.minOrder, required this.status, required this.reason, this.endsAt});
  final String code;
  final double amount, minOrder;
  final DateTime? endsAt;
  final String status, reason;

  bool get available => status == 'Available';

  factory ReferralCoupon.fromJson(Map<String, dynamic> j) => ReferralCoupon(
    code: '${j['code']}',
    amount: (j['amount'] as num? ?? 0).toDouble(),
    minOrder: (j['minOrder'] as num? ?? 0).toDouble(),
    endsAt: j['endsAt'] == null ? null : DateTime.tryParse('${j['endsAt']}')?.toLocal(),
    status: '${j['status'] ?? 'Available'}',
    reason: '${j['reason'] ?? 'Friend'}',
  );
}

/// The referral page: what a referral gives, the customer's own code and how it went.
class ReferralInfo {
  const ReferralInfo({
    this.code,
    this.enabled = false,
    this.friendAmount = 0,
    this.referrerAmount = 0,
    this.minOrder = 0,
    this.validDays = 30,
    this.invited = 0,
    this.rewarded = 0,
    this.canEnterCode = false,
    this.coupons = const [],
  });
  final String? code;
  final bool enabled, canEnterCode;
  final double friendAmount, referrerAmount, minOrder;
  final int validDays, invited, rewarded;
  final List<ReferralCoupon> coupons;

  factory ReferralInfo.fromJson(Map<String, dynamic> j) {
    final s = (j['settings'] as Map?)?.cast<String, dynamic>() ?? const {};
    return ReferralInfo(
      code: j['code'] as String?,
      enabled: s['isEnabled'] == true,
      friendAmount: (s['friendAmount'] as num? ?? 0).toDouble(),
      referrerAmount: (s['referrerAmount'] as num? ?? 0).toDouble(),
      minOrder: (s['minOrder'] as num? ?? 0).toDouble(),
      validDays: (s['validDays'] as num? ?? 30).toInt(),
      invited: (j['invited'] as num? ?? 0).toInt(),
      rewarded: (j['rewarded'] as num? ?? 0).toInt(),
      canEnterCode: j['canEnterCode'] == true,
      coupons: [for (final c in (j['coupons'] as List? ?? const [])) ReferralCoupon.fromJson((c as Map).cast<String, dynamic>())],
    );
  }
}

/// The coupon a friend got for entering a code.
class AppliedReferral {
  const AppliedReferral({required this.couponCode, required this.amount, required this.minOrder});
  final String couponCode;
  final double amount, minOrder;
}

/// Refer a friend (`api/customer/referral`). A refusal is an [ApiException] whose message is the server's sentence.
abstract class ReferralRepository {
  Future<ReferralInfo> mine();
  Future<AppliedReferral> apply(String code);
}

class ApiReferralRepository implements ReferralRepository {
  ApiReferralRepository(this._api);
  final ApiClient _api;

  @override
  Future<ReferralInfo> mine() => _api.get('/api/customer/referral', parse: (d) => ReferralInfo.fromJson((d as Map).cast<String, dynamic>()));

  @override
  Future<AppliedReferral> apply(String code) => _api.post(
    '/api/customer/referral/apply',
    body: {'code': code},
    parse: (d) {
      final j = (d as Map).cast<String, dynamic>();
      return AppliedReferral(couponCode: '${j['couponCode']}', amount: (j['amount'] as num? ?? 0).toDouble(), minOrder: (j['minOrder'] as num? ?? 0).toDouble());
    },
  );
}

/// Offline development and previews: referrals are on with a fixed code.
class LocalReferralRepository implements ReferralRepository {
  @override
  Future<ReferralInfo> mine() async => const ReferralInfo(code: 'QCDEMO1', enabled: true, friendAmount: 50, referrerAmount: 50, minOrder: 199, canEnterCode: true);

  @override
  Future<AppliedReferral> apply(String code) async => const AppliedReferral(couponCode: 'RFDEMO12', amount: 50, minOrder: 199);
}
