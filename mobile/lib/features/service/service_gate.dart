import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:lucide_icons_flutter/lucide_icons.dart';

import '../../core/l10n.dart';
import '../../core/service_status.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../ads/ad_banner.dart' show urlOpenerProvider;

/// Stands over the whole app: "Update required" and "We will be back soon" pages, an offer to update, and an offline bar. The app stays
/// where it was underneath, so nothing the customer typed is lost.
class ServiceGate extends ConsumerStatefulWidget {
  const ServiceGate({super.key, required this.child});
  final Widget child;

  @override
  ConsumerState<ServiceGate> createState() => _ServiceGateState();
}

class _ServiceGateState extends ConsumerState<ServiceGate> with WidgetsBindingObserver {
  AppStatus? _status;
  bool _later = false;
  Timer? _retry;
  late final ServiceHealth _health = ref.read(serviceHealthProvider);

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _health.addListener(_changed);
    _check();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _check();
  }

  @override
  void dispose() {
    _retry?.cancel();
    _health.removeListener(_changed);
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  void _changed() {
    // A request may report during a build, so the screen is changed just after it.
    scheduleMicrotask(() {
      if (!mounted) return;
      setState(() {});
      _keepAsking();
    });
  }

  Future<void> _check() async {
    try {
      final status = await ref.read(appStatusSourceProvider)();
      if (!mounted || status == null) return;
      setState(() => _status = status);
      _keepAsking();
    } catch (_) {
      // No answer is not a reason to stop anyone; requests report offline and maintenance themselves.
    }
  }

  bool get _maintenance => _health.maintenance != null || (_status?.maintenance ?? false);

  /// While away for maintenance or offline, the server is asked again from time to time so the app comes back by itself.
  void _keepAsking() {
    if (_maintenance || _health.offline) {
      _retry ??= Timer.periodic(const Duration(seconds: 30), (_) => _check());
    } else {
      _retry?.cancel();
      _retry = null;
    }
  }

  Future<void> _update(String url) async {
    final uri = Uri.tryParse(url);
    if (uri != null && uri.scheme == 'https') await ref.read(urlOpenerProvider).open(uri);
  }

  @override
  Widget build(BuildContext context) {
    final status = _status;
    final store = status?.storeUrl;
    Widget? page;
    if (status != null && status.updateRequired()) {
      page = _Page(
        icon: LucideIcons.download,
        title: context.tr('Update required'),
        message: context.tr('Please update the app to keep shopping.'),
        action: store == null ? null : context.tr('Update now'),
        onAction: store == null ? null : () => _update(store),
      );
    } else if (_maintenance) {
      page = _Page(
        icon: LucideIcons.wrench,
        title: context.tr('We will be back soon'),
        message: _health.maintenance ?? status?.message ?? context.tr('We are doing some maintenance. Please try again shortly.'),
        action: context.tr('Retry'),
        onAction: _check,
      );
    }

    final offer = page == null && !_later && status != null && status.updateAvailable();
    return Stack(
      children: [
        Column(
          children: [
            if (_health.offline) _OfflineBar(onRetry: _check),
            Expanded(
              // The bar already keeps clear of the status bar.
              child: MediaQuery.removePadding(context: context, removeTop: _health.offline, child: widget.child),
            ),
          ],
        ),
        if (offer)
          Positioned(
            left: 12,
            right: 12,
            bottom: 90,
            child: SafeArea(
              child: Surface(
                child: Row(
                  children: [
                    Expanded(
                      child: Text(context.tr('A new version is available.'), style: TextStyle(color: context.pal.onCard, fontWeight: FontWeight.w800, decoration: TextDecoration.none, fontSize: 14)),
                    ),
                    TextButton(onPressed: () => setState(() => _later = true), child: Text(context.tr('Later'))),
                    if (store != null) TextButton(onPressed: () => _update(store), child: Text(context.tr('Update'))),
                  ],
                ),
              ),
            ),
          ),
        if (page != null) Positioned.fill(child: page),
      ],
    );
  }
}

class _OfflineBar extends StatelessWidget {
  const _OfflineBar({required this.onRetry});
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => Material(
    color: Pal.ink,
    child: SafeArea(
      bottom: false,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 4, 8, 4),
        child: Row(
          children: [
            const Icon(LucideIcons.wifiOff, size: 18, color: Colors.white),
            const SizedBox(width: 10),
            Expanded(child: Text(context.tr('No internet connection'), style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 13))),
            TextButton(onPressed: onRetry, child: Text(context.tr('Retry'), style: const TextStyle(color: Pal.yellow, fontWeight: FontWeight.w900))),
          ],
        ),
      ),
    ),
  );
}

class _Page extends StatelessWidget {
  const _Page({required this.icon, required this.title, required this.message, this.action, this.onAction});
  final IconData icon;
  final String title, message;
  final String? action;
  final VoidCallback? onAction;

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: context.pal.gradient.first,
    body: SafeArea(child: EmptyState(icon: icon, title: title, message: message, actionLabel: action, onAction: onAction)),
  );
}
