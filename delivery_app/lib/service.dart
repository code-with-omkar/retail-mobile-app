import 'dart:async';

import 'package:flutter/material.dart';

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

/// Stands over the app: "Update required" and "We will be back soon" pages, and an offer to update.
class ServiceGate extends StatefulWidget {
  const ServiceGate({super.key, required this.child, required this.check, required this.open, this.recheck});
  final Widget child;
  final Future<AppStatus?> Function() check;
  final Future<bool> Function(Uri uri) open;

  /// Fires when a request was told the server is in maintenance.
  final Listenable? recheck;

  @override
  State<ServiceGate> createState() => _ServiceGateState();
}

class _ServiceGateState extends State<ServiceGate> with WidgetsBindingObserver {
  AppStatus? _status;
  bool _later = false;
  Timer? _again;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    widget.recheck?.addListener(_check);
    _check();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _check();
  }

  @override
  void dispose() {
    _again?.cancel();
    widget.recheck?.removeListener(_check);
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  Future<void> _check() async {
    try {
      final status = await widget.check();
      if (!mounted || status == null) return;
      setState(() => _status = status);
      if (status.maintenance) {
        _again ??= Timer.periodic(const Duration(seconds: 30), (_) => _check());
      } else {
        _again?.cancel();
        _again = null;
      }
    } catch (_) {
      // No answer is not a reason to stop anyone.
    }
  }

  Future<void> _update(String url) async {
    final uri = Uri.tryParse(url);
    if (uri != null && uri.scheme == 'https') await widget.open(uri);
  }

  @override
  Widget build(BuildContext context) {
    final status = _status;
    final store = status?.storeUrl;
    Widget? page;
    if (status != null && status.updateRequired()) {
      page = FullPageMessage(
        icon: Icons.system_update,
        title: 'Update required',
        message: 'Please update the app to continue delivering.',
        action: store == null ? null : 'Update now',
        onAction: store == null ? null : () => _update(store),
      );
    } else if (status != null && status.maintenance) {
      page = FullPageMessage(
        icon: Icons.build_outlined,
        title: 'We will be back soon',
        message: status.message ?? 'We are doing some maintenance. Please try again shortly.',
        action: 'Retry',
        onAction: _check,
      );
    }

    final offer = page == null && !_later && status != null && status.updateAvailable();
    return Stack(children: [
      widget.child,
      if (offer)
        Positioned(
          left: 12,
          right: 12,
          bottom: 16,
          child: SafeArea(
            child: Card(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(16, 4, 8, 4),
                child: Row(children: [
                  const Expanded(child: Text('A new version is available.', style: TextStyle(fontWeight: FontWeight.w800))),
                  TextButton(onPressed: () => setState(() => _later = true), child: const Text('Later')),
                  if (store != null) TextButton(onPressed: () => _update(store), child: const Text('Update')),
                ]),
              ),
            ),
          ),
        ),
      if (page != null) Positioned.fill(child: Scaffold(body: SafeArea(child: page))),
    ]);
  }
}

/// A picture, a heading, a line and one button, in the middle of the screen.
class FullPageMessage extends StatelessWidget {
  const FullPageMessage({super.key, required this.icon, required this.title, required this.message, this.messageKey, this.action, this.onAction});
  final IconData icon;
  final String title, message;
  final Key? messageKey;
  final String? action;
  final VoidCallback? onAction;

  @override
  Widget build(BuildContext context) => Center(
        child: Padding(
          padding: const EdgeInsets.all(32),
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            Icon(icon, size: 64),
            const SizedBox(height: 16),
            Text(title, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w900)),
            const SizedBox(height: 8),
            Text(message, key: messageKey, textAlign: TextAlign.center),
            if (action != null) ...[const SizedBox(height: 24), FilledButton(onPressed: onAction, child: Text(action!))],
          ]),
        ),
      );
}

/// Shown in place of a part of a screen that failed to draw.
class BrokenPart extends StatelessWidget {
  const BrokenPart({super.key});

  @override
  Widget build(BuildContext context) => const Directionality(
        textDirection: TextDirection.ltr,
        child: ColoredBox(
          color: Color(0xFFF2F0F4),
          child: Center(child: Padding(padding: EdgeInsets.all(12), child: Text('Something went wrong here. Please go back and try again.', textAlign: TextAlign.center, style: TextStyle(color: Color(0xFF141118), fontSize: 13)))),
        ),
      );
}
