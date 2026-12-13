import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:lucide_icons_flutter/lucide_icons.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/api/api_exception.dart';
import '../../data/providers.dart';
import '../../data/repositories/referral_repository.dart';
import '../ads/ad_banner.dart' show urlOpenerProvider;
import '../offers/offers_widgets.dart' show offerDate;

/// Refer a friend: the customer's own code to share, the bonus each side gets (the administrator sets it), a place to enter a friend's code
/// and the customer's bonus coupons.
class ReferralScreen extends ConsumerStatefulWidget {
  const ReferralScreen({super.key});

  @override
  ConsumerState<ReferralScreen> createState() => _ReferralScreenState();
}

class _ReferralScreenState extends ConsumerState<ReferralScreen> {
  final _code = TextEditingController();
  bool _busy = false;
  String? _error;
  AppliedReferral? _applied;

  @override
  void dispose() {
    _code.dispose();
    super.dispose();
  }

  void _say(String message) => ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));

  Future<void> _copy(String code) async {
    await Clipboard.setData(ClipboardData(text: code));
    if (mounted) _say(context.tr('Code copied'));
  }

  Future<void> _share(ReferralInfo info) async {
    final text = context.tr('Join me on QuickCart! Use my code {code} to get ₹{amt} off your first order.', {'code': info.code ?? '', 'amt': amount(info.friendAmount)});
    final opened = await ref.read(urlOpenerProvider).open(Uri.parse('https://wa.me/?text=${Uri.encodeComponent(text)}'));
    if (!opened && mounted) await _copy(info.code ?? '');
  }

  Future<void> _apply() async {
    final typed = _code.text.trim();
    if (typed.isEmpty || _busy) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final applied = await ref.read(referralRepositoryProvider).apply(typed);
      if (!mounted) return;
      ref.invalidate(referralProvider);
      setState(() => _applied = applied);
    } on ApiException catch (e) {
      if (!mounted) return;
      // The server's own sentence says what is wrong with the code; a network failure gets the usual message.
      setState(() => _error = e is NetworkException || e is TimeoutApiException ? context.tr(e.userMessageKey) : context.tr(e.message));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final info = ref.watch(referralProvider);
    return AppScaffold(
      appBar: appTopBar(context, context.tr('Refer a friend')),
      body: info.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (e, _) => ErrorState(error: e, onRetry: () => ref.invalidate(referralProvider)),
        data: (data) => !data.enabled
            ? EmptyState(icon: LucideIcons.gift, title: context.tr('Referrals are not available right now.'), message: context.tr('Check back soon.'))
            : _body(context, data),
      ),
    );
  }

  Widget _body(BuildContext context, ReferralInfo info) {
    final p = context.pal;
    final min = info.minOrder;
    return RefreshIndicator(
      onRefresh: () async => ref.refresh(referralProvider.future),
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(QC.gutter, 8, QC.gutter, 32),
        children: [
          Container(
            padding: const EdgeInsets.all(18),
            decoration: BoxDecoration(color: Pal.yellow, borderRadius: BorderRadius.circular(QC.rBanner)),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Icon(LucideIcons.gift, size: 34, color: Pal.ink),
                const SizedBox(height: 10),
                Text(context.tr('Give ₹{friend}, get ₹{referrer}', {'friend': amount(info.friendAmount), 'referrer': amount(info.referrerAmount)}), style: QC.display(24, color: Pal.ink, height: 1.1)),
                const SizedBox(height: 8),
                Text(
                  min > 0
                      ? context.tr('Your friend gets ₹{friend} off a first order of ₹{min} or more. You get ₹{referrer} when that order is delivered.', {'friend': amount(info.friendAmount), 'min': amount(min), 'referrer': amount(info.referrerAmount)})
                      : context.tr('Your friend gets ₹{friend} off their first order. You get ₹{referrer} when that order is delivered.', {'friend': amount(info.friendAmount), 'referrer': amount(info.referrerAmount)}),
                  style: const TextStyle(color: Pal.ink, fontSize: 13, height: 1.35),
                ),
              ],
            ),
          ),
          const SizedBox(height: 16),
          Surface(
            bordered: true,
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(context.tr('Your code'), style: TextStyle(color: p.mutedOnCard, fontSize: 12, fontWeight: FontWeight.w700)),
                const SizedBox(height: 6),
                Row(
                  children: [
                    Expanded(child: SelectableText(info.code ?? '', key: const Key('referral-code'), style: QC.display(28, color: p.onCard))),
                    IconButton(tooltip: context.tr('Copy code'), onPressed: info.code == null ? null : () => _copy(info.code!), icon: Icon(LucideIcons.copy, color: p.onCard)),
                  ],
                ),
                const SizedBox(height: 10),
                PillButton(context.tr('Share on WhatsApp'), height: 52, onPressed: info.code == null ? null : () => _share(info)),
              ],
            ),
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(child: _Stat(info.invited, context.tr('Friends joined'))),
              const SizedBox(width: 12),
              Expanded(child: _Stat(info.rewarded, context.tr('Bonuses earned'))),
            ],
          ),
          if (info.canEnterCode || _applied != null) ...[
            const SizedBox(height: 20),
            Text(context.tr('Got a code from a friend?'), style: QC.display(18, color: p.onGround)),
            const SizedBox(height: 8),
            if (_applied != null)
              Surface(
                color: const Color(0xFFE3F7EA),
                child: Row(
                  children: [
                    const Icon(LucideIcons.circleCheck, color: Color(0xFF14A44D)),
                    const SizedBox(width: 10),
                    Expanded(child: Text(context.tr('Done! Use {code} on your first order.', {'code': _applied!.couponCode}), style: const TextStyle(color: Pal.ink, fontWeight: FontWeight.w800))),
                  ],
                ),
              )
            else ...[
              TextField(
                controller: _code,
                key: const Key('friend-code'),
                textCapitalization: TextCapitalization.characters,
                inputFormatters: [LengthLimitingTextInputFormatter(12)],
                decoration: InputDecoration(hintText: context.tr('Enter your friend code'), errorText: _error),
                onSubmitted: (_) => _apply(),
              ),
              const SizedBox(height: 10),
              PillButton(context.tr(_busy ? 'Please wait…' : 'Apply code'), height: 52, onPressed: _busy ? null : _apply),
            ],
          ],
          if (info.coupons.isNotEmpty) ...[
            const SizedBox(height: 20),
            Text(context.tr('Your bonus coupons'), style: QC.display(18, color: p.onGround)),
            const SizedBox(height: 8),
            for (final c in info.coupons) ...[_CouponRow(c, onCopy: () => _copy(c.code)), const SizedBox(height: 8)],
            Text(context.tr('Type the code in your cart to use it.'), style: TextStyle(color: p.mutedOnGround, fontSize: 12)),
          ],
        ],
      ),
    );
  }
}

class _Stat extends StatelessWidget {
  const _Stat(this.value, this.label);
  final int value;
  final String label;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Surface(
      child: Column(
        children: [
          Text('$value', style: QC.display(26, color: p.onCard)),
          Text(label, textAlign: TextAlign.center, style: TextStyle(color: p.mutedOnCard, fontSize: 11, fontWeight: FontWeight.w700)),
        ],
      ),
    );
  }
}

class _CouponRow extends StatelessWidget {
  const _CouponRow(this.coupon, {required this.onCopy});
  final ReferralCoupon coupon;
  final VoidCallback onCopy;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final live = coupon.available;
    return Opacity(
      opacity: live ? 1 : .55,
      child: Surface(
        bordered: true,
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(coupon.code, style: TextStyle(color: p.onCard, fontSize: 16, fontWeight: FontWeight.w900, letterSpacing: .5)),
                  const SizedBox(height: 2),
                  Text(
                    coupon.minOrder > 0
                        ? context.tr('₹{amt} off · on orders of ₹{min} or more', {'amt': amount(coupon.amount), 'min': amount(coupon.minOrder)})
                        : context.tr('₹{amt} off', {'amt': amount(coupon.amount)}),
                    style: TextStyle(color: p.mutedOnCard, fontSize: 12),
                  ),
                  if (live && coupon.endsAt != null) Text(context.tr('Valid till {date}', {'date': offerDate(coupon.endsAt!)}), style: TextStyle(color: p.mutedOnCard, fontSize: 12)),
                ],
              ),
            ),
            if (live)
              IconButton(tooltip: context.tr('Copy code'), onPressed: onCopy, icon: Icon(LucideIcons.copy, color: p.onCard))
            else
              Text(context.tr(coupon.status), style: TextStyle(color: p.mutedOnCard, fontWeight: FontWeight.w800)),
          ],
        ),
      ),
    );
  }
}
