import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:url_launcher/url_launcher.dart';

import 'api.dart';
import 'passwordless.dart';
import 'passwords.dart';
import 'location.dart';
import 'push.dart';
import 'service.dart';
import 'theme.dart';

typedef OpenUri = Future<bool> Function(Uri uri);

Future<bool> _defaultOpen(Uri uri) => launchUrl(uri);

String rupees(double v) => '₹${v == v.roundToDouble() ? v.toStringAsFixed(0) : v.toStringAsFixed(2)}';

class PartnerApp extends StatelessWidget {
  const PartnerApp({super.key, required this.api, this.push = const NoPush(), this.open = _defaultOpen, this.pollEvery = const Duration(seconds: 20), this.locate = currentPosition, this.shareEvery = const Duration(seconds: 20), this.status, this.recheck});

  /// Asks the server for its status; null in tests.
  final Future<AppStatus?> Function()? status;
  final Listenable? recheck;
  final DeliveryApi api;
  final PushClient push;
  final OpenUri open;
  final Duration pollEvery;
  final LocationSource locate;
  final Duration shareEvery;

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'QuickCart Delivery',
        debugShowCheckedModeBanner: false,
        theme: QC.theme(Brightness.light),
        darkTheme: QC.theme(Brightness.dark),
        themeMode: ThemeMode.system,
        builder: (_, child) => status == null ? child! : ServiceGate(check: status!, recheck: recheck, open: open, child: child!),
        home: _Gate(api: api, push: push, open: open, pollEvery: pollEvery, locate: locate, shareEvery: shareEvery),
      );
}

class _Gate extends StatefulWidget {
  const _Gate({required this.api, required this.push, required this.open, required this.pollEvery, required this.locate, required this.shareEvery});
  final DeliveryApi api;
  final PushClient push;
  final OpenUri open;
  final Duration pollEvery;
  final LocationSource locate;
  final Duration shareEvery;
  @override
  State<_Gate> createState() => _GateState();
}

class _GateState extends State<_Gate> {
  bool _checking = true;
  bool _signedIn = false;

  @override
  void initState() {
    super.initState();
    widget.api.restore().then((ok) {
      if (mounted) setState(() { _signedIn = ok; _checking = false; });
    }).catchError((_) {
      if (mounted) setState(() => _checking = false);
    });
  }

  @override
  Widget build(BuildContext context) {
    if (_checking) return const Scaffold(body: Center(child: CircularProgressIndicator()));
    if (_signedIn && widget.api.mustChangePassword) {
      return ChangePasswordScreen(
        api: widget.api,
        forced: true,
        onDone: () => setState(() {}),
        onSignOut: () async {
          await widget.api.signOut();
          if (mounted) setState(() => _signedIn = false);
        },
      );
    }
    return _signedIn
        ? DeliveriesScreen(api: widget.api, push: widget.push, open: widget.open, pollEvery: widget.pollEvery, locate: widget.locate, shareEvery: widget.shareEvery, onSignedOut: () => setState(() => _signedIn = false))
        : LoginScreen(api: widget.api, onSignedIn: () => setState(() => _signedIn = true));
  }
}

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.api, required this.onSignedIn});
  final DeliveryApi api;
  final VoidCallback onSignedIn;
  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _user = TextEditingController();
  final _pass = TextEditingController();
  String? _error;
  bool _busy = false;

  Future<void> _go() async {
    if (_busy) return;
    if (_user.text.trim().isEmpty || _pass.text.isEmpty) {
      setState(() => _error = 'Enter your username and password.');
      return;
    }

    setState(() { _busy = true; _error = null; });
    try {
      await widget.api.signIn(_user.text, _pass.text);
      if (mounted) widget.onSignedIn();
    } on ApiError catch (e) {
      if (mounted) setState(() { _busy = false; _error = e.message; });
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        body: SafeArea(
          child: ListView(padding: const EdgeInsets.all(24), children: [
            const SizedBox(height: 40),
            Align(alignment: Alignment.centerLeft, child: Container(width: 72, height: 72, decoration: BoxDecoration(color: Pal.yellow, borderRadius: BorderRadius.circular(22)), child: const Icon(Icons.delivery_dining, size: 40, color: Pal.ink))),
            const SizedBox(height: 20),
            Text('QuickCart Delivery', style: QC.display(30)),
            const SizedBox(height: 6),
            Text('Sign in to see your deliveries.', style: TextStyle(color: context.pal.muted, fontSize: 15)),
            const SizedBox(height: 28),
            TextField(controller: _user, key: const Key('username'), decoration: const InputDecoration(labelText: 'Username or email'), keyboardType: TextInputType.emailAddress, autocorrect: false),
            const SizedBox(height: 16),
            TextField(controller: _pass, key: const Key('password'), decoration: const InputDecoration(labelText: 'Password'), obscureText: true, onSubmitted: (_) => _go()),
            if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(_error!, key: const Key('error'), style: TextStyle(color: context.pal.error, fontWeight: FontWeight.w700))),
            const SizedBox(height: 24),
            FilledButton(onPressed: _busy ? null : _go, child: Text(_busy ? 'Signing in…' : 'Sign in')),
            TextButton(onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => ForgotPasswordScreen(api: widget.api))), child: const Text('Forgot password?')),
            if (widget.api is PasswordlessApi) PasswordlessButtons(api: widget.api as PasswordlessApi, onSignedIn: widget.onSignedIn),
          ]),
        ),
      );
}

class DeliveriesScreen extends StatefulWidget {
  const DeliveriesScreen({super.key, required this.api, this.push = const NoPush(), required this.open, required this.pollEvery, required this.onSignedOut, this.locate = currentPosition, this.shareEvery = const Duration(seconds: 20)});
  final DeliveryApi api;
  final PushClient push;

  /// Where the phone is, and how often it is told to the server while an order is out for delivery.
  final LocationSource locate;
  final Duration shareEvery;
  final OpenUri open;
  final Duration pollEvery;
  final VoidCallback onSignedOut;
  @override
  State<DeliveriesScreen> createState() => _DeliveriesScreenState();
}

class _DeliveriesScreenState extends State<DeliveriesScreen> {
  List<Delivery>? _items;
  String? _error;
  Timer? _timer;
  Timer? _shareTimer;
  bool _sharing = false;
  final _pushed = <StreamSubscription<Object?>>[];
  String? _pushToken;

  @override
  void initState() {
    super.initState();
    _load();
    _timer = Timer.periodic(widget.pollEvery, (_) => _load());
    _shareTimer = Timer.periodic(widget.shareEvery, (_) => _share());
    _pushed
      ..add(widget.push.arrivals.listen(_arrived))
      ..add(widget.push.taps.listen((_) => _load()))
      ..add(widget.push.tokenChanges.listen((_) => _register()));
    _register();
  }

  /// A failure only means no push until the app is opened again; the list still refreshes by itself.
  Future<void> _register() async {
    if (!widget.push.available) return;
    try {
      final token = await widget.push.token();
      if (token == null) return;
      _pushToken = token;
      await widget.api.registerDevice(token);
    } catch (e) {
      debugPrint('Push registration failed: $e');
    }
  }

  void _arrived(PushNotice notice) {
    _load();
    final text = [notice.title, notice.body].where((part) => part.isNotEmpty).join('\n');
    if (mounted && text.isNotEmpty) ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(text)));
  }

  /// Stops messages to this phone; [tellServer] only while still signed in.
  Future<void> _dropPush({required bool tellServer}) async {
    if (!widget.push.available) return;
    try {
      final token = _pushToken;
      if (tellServer && token != null) await widget.api.removeDevice(token).timeout(const Duration(seconds: 5));
    } catch (e) {
      debugPrint('Removing the push address failed: $e');
    }
    try {
      await widget.push.deleteToken();
    } catch (e) {
      debugPrint('Dropping the push address failed: $e');
    }
  }

  /// While any order is out for delivery the phone's position goes to the server (the customer sees distance and ETA). Nothing is sent otherwise.
  Future<void> _share() async {
    final out = _items?.where((d) => d.isOut).toList() ?? const <Delivery>[];
    if (_sharing || out.isEmpty) return;
    _sharing = true;
    try {
      final here = await widget.locate();
      if (here == null) return;
      for (final d in out) {
        try {
          await widget.api.shareLocation(d.orderId, here.latitude, here.longitude);
        } on ApiError {
          // The next list refresh shows what changed; sharing is best effort.
        }
      }
    } finally {
      _sharing = false;
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    _shareTimer?.cancel();
    for (final subscription in _pushed) {
      subscription.cancel();
    }
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final list = await widget.api.mine();
      if (mounted) setState(() { _items = list; _error = null; });
    } on ApiError catch (e) {
      if (!mounted) return;
      if (e.status == 401) {
        _dropPush(tellServer: false);
        widget.onSignedOut();
        return;
      }
      setState(() => _error = e.message);
    }
  }

  Future<void> _signOut() async {
    await _dropPush(tellServer: true);
    await widget.api.signOut();
    if (mounted) widget.onSignedOut();
  }

  @override
  Widget build(BuildContext context) {
    final items = _items;
    final todo = items?.where((d) => !d.isDone).toList() ?? const <Delivery>[];
    final done = items?.where((d) => d.isDone).toList() ?? const <Delivery>[];
    return Scaffold(
      appBar: AppBar(title: const Text('My deliveries'), actions: [
        IconButton(
          tooltip: 'Change password',
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (page) => ChangePasswordScreen(api: widget.api, onDone: () => Navigator.of(page).pop()))),
          icon: const Icon(Icons.lock_outline),
        ),
        IconButton(tooltip: 'Sign out', onPressed: _signOut, icon: const Icon(Icons.logout)),
      ]),
      body: RefreshIndicator(
        onRefresh: _load,
        child: items == null && _error == null
            ? ListView(children: const [SizedBox(height: 200), Center(child: CircularProgressIndicator())])
            : items == null
            // Nothing could be loaded at all: a page of its own, which can also be pulled down to try again.
            ? ListView(children: [const SizedBox(height: 80), FullPageMessage(icon: Icons.cloud_off, title: 'Could not load', message: _error!, messageKey: const Key('list-error'), action: 'Retry', onAction: _load)])
            : ListView(padding: const EdgeInsets.all(16), children: [
                if (_error != null) Padding(padding: const EdgeInsets.only(bottom: 12), child: Text('Could not refresh. Showing the last update.', key: const Key('list-error'), style: TextStyle(color: context.pal.error, fontWeight: FontWeight.w700))),
                if (items.isEmpty) const Padding(padding: EdgeInsets.only(top: 80), child: Center(child: Text('Nothing to deliver right now.'))),
                if (todo.any((d) => d.isOut)) const Padding(padding: EdgeInsets.only(bottom: 8), child: Text('Sharing your distance with the customer while you deliver.', key: Key('sharing-note'), style: TextStyle(fontSize: 12))),
                if (todo.isNotEmpty) const _Heading('To do'),
                for (final d in todo) _Card(d, () => _openDetail(d)),
                if (done.isNotEmpty) const _Heading('Delivered in the last day'),
                for (final d in done) _Card(d, () => _openDetail(d)),
              ]),
      ),
    );
  }

  Future<void> _openDetail(Delivery d) async {
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => DetailScreen(delivery: d, api: widget.api, open: widget.open)));
    await _load();
  }
}

class _Heading extends StatelessWidget {
  const _Heading(this.text);
  final String text;
  @override
  Widget build(BuildContext context) => Padding(padding: const EdgeInsets.fromLTRB(4, 8, 4, 8), child: Text(text, style: const TextStyle(fontWeight: FontWeight.w900, fontSize: 16)));
}

class _Card extends StatelessWidget {
  const _Card(this.d, this.onTap);
  final Delivery d;
  final VoidCallback onTap;
  @override
  Widget build(BuildContext context) => Card(
        margin: const EdgeInsets.only(bottom: 12),
        child: InkWell(
          onTap: onTap,
          borderRadius: BorderRadius.circular(QC.rCard),
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(children: [
                Expanded(child: Text(d.storeName, style: const TextStyle(fontWeight: FontWeight.w900, fontSize: 16))),
                _Chip(d.isReady ? 'Pick up' : d.isOut ? 'On the way' : 'Delivered', d.isDone ? context.pal.success : Pal.yellow),
              ]),
              if (d.placedText() case final placed?) Text(placed, key: const Key('placed-line'), style: TextStyle(color: context.pal.muted)),
              const SizedBox(height: 8),
              Text(d.receiverName ?? 'Customer', style: const TextStyle(fontWeight: FontWeight.w700)),
              Text(d.address, maxLines: 2, overflow: TextOverflow.ellipsis),
              if (d.windowText() case final window?) Padding(padding: const EdgeInsets.only(top: 6), child: Text('Deliver $window', key: const Key('window-line'), style: TextStyle(fontWeight: FontWeight.w800, color: context.pal.accent))),
              const SizedBox(height: 8),
              Text(d.cashToCollect > 0 ? 'Collect ${rupees(d.cashToCollect)} cash' : 'Paid online', style: const TextStyle(fontWeight: FontWeight.w800)),
            ]),
          ),
        ),
      );
}

class _Chip extends StatelessWidget {
  const _Chip(this.label, this.color);
  final String label;
  final Color color;
  @override
  Widget build(BuildContext context) => Container(padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4), decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(999)), child: Text(label, style: TextStyle(fontWeight: FontWeight.w800, fontSize: 12, color: color == Pal.yellow ? Pal.ink : context.pal.onSuccess)));
}

class DetailScreen extends StatefulWidget {
  const DetailScreen({super.key, required this.delivery, required this.api, required this.open});
  final Delivery delivery;
  final DeliveryApi api;
  final OpenUri open;
  @override
  State<DetailScreen> createState() => _DetailScreenState();
}

class _DetailScreenState extends State<DetailScreen> {
  late Delivery d = widget.delivery;
  final _otp = TextEditingController();
  late final _cash = TextEditingController(text: d.cashToCollect > 0 ? d.cashToCollect.toStringAsFixed(d.cashToCollect == d.cashToCollect.roundToDouble() ? 0 : 2) : '0');
  String? _error;
  bool _busy = false;

  Future<void> _run(Future<Delivery> Function() action) async {
    if (_busy) return;
    setState(() { _busy = true; _error = null; });
    try {
      final next = await action();
      if (mounted) setState(() { d = next; _busy = false; });
    } on ApiError catch (e) {
      if (mounted) setState(() { _busy = false; _error = e.message; });
    }
  }

  /// Checks what the partner typed before asking the server, so a slip costs no round trip: a full 4-digit code, and a cash amount when cash is due.
  Future<void> _deliver() async {
    if (_otp.text.length != 4) {
      setState(() => _error = 'Enter the 4-digit code from the customer.');
      return;
    }
    final cash = d.cashToCollect > 0 ? double.tryParse(_cash.text.trim()) : 0.0;
    if (cash == null || cash < 0) {
      setState(() => _error = 'Enter the cash you collected.');
      return;
    }
    await _run(() => widget.api.deliver(d.orderId, otp: _otp.text, cash: cash));
  }

  /// Under the cash field: says when the amount typed is not the amount due, before the partner confirms.
  String? get _cashNote {
    if (d.cashToCollect <= 0) return null;
    final typed = double.tryParse(_cash.text.trim());
    if (typed == null || (typed - d.cashToCollect).abs() < 0.005) return null;
    return typed < d.cashToCollect ? 'Less than the ${rupees(d.cashToCollect)} to collect.' : 'More than the ${rupees(d.cashToCollect)} to collect.';
  }

  /// Hands the order back to the store with the reason; it leaves this partner's list.
  Future<void> _couldNotDeliver() async {
    final told = await showDialog<(String, String)>(context: context, builder: (_) => const _FailedDialog());
    if (told == null || !mounted) return;
    setState(() { _busy = true; _error = null; });
    try {
      await widget.api.reportFailed(d.orderId, reason: told.$1, note: told.$2.isEmpty ? null : told.$2);
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('The store has been told. Take the order back to it.')));
      Navigator.of(context).pop();
    } on ApiError catch (e) {
      if (mounted) setState(() { _busy = false; _error = e.message; });
    }
  }

  Future<void> _call(String? phone) async {
    if (phone == null) return;
    if (!await widget.open(Uri(scheme: 'tel', path: phone)) && mounted) {
      ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('Could not open the phone app.')));
    }
  }

  Future<void> _navigate() async {
    final uri = Uri.parse('geo:${d.latitude},${d.longitude}?q=${d.latitude},${d.longitude}(${Uri.encodeComponent(d.address)})');
    if (!await widget.open(uri) && mounted) {
      ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('No maps app found.')));
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(d.storeName, style: const TextStyle(fontSize: 18)), if (d.placedText() case final placed?) Text(placed, style: const TextStyle(fontSize: 12))])),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          Row(children: [_Chip(d.isReady ? 'Pick up at the store' : d.isOut ? 'On the way' : 'Delivered', d.isDone ? context.pal.success : Pal.yellow)]),
          const SizedBox(height: 16),
          _Block('Pick up from', [Text(d.storeName, style: const TextStyle(fontWeight: FontWeight.w800)), if (d.storePhone != null) TextButton.icon(onPressed: () => _call(d.storePhone), icon: const Icon(Icons.call_outlined), label: const Text('Call store'))]),
          _Block('Deliver to', [
            Text(d.receiverName ?? 'Customer', style: const TextStyle(fontWeight: FontWeight.w800)),
            Text(d.address),
            if (d.windowText() case final window?) Text('Deliver $window', key: const Key('window-line'), style: TextStyle(fontWeight: FontWeight.w800, color: context.pal.accent)),
            Wrap(spacing: 8, children: [
              if (d.receiverPhone != null) TextButton.icon(onPressed: () => _call(d.receiverPhone), icon: const Icon(Icons.call_outlined), label: const Text('Call customer')),
              TextButton.icon(onPressed: _navigate, icon: const Icon(Icons.navigation_outlined), label: const Text('Navigate')),
            ]),
          ]),
          _Block('Items', [for (final i in d.items) Text(i)]),
          _Block('Payment', [Text(d.cashToCollect > 0 ? 'Collect ${rupees(d.cashToCollect)} in cash' : 'Paid online — collect nothing', key: const Key('cash-line'), style: const TextStyle(fontWeight: FontWeight.w900, fontSize: 16))]),
          const SizedBox(height: 8),
          if (d.isReady) FilledButton(key: const Key('pickup'), onPressed: _busy ? null : () => _run(() => widget.api.pickUp(d.orderId)), child: Text(_busy ? 'Please wait…' : 'I picked it up')),
          if (d.isOut) ...[
            TextField(
              key: const Key('otp'),
              controller: _otp,
              decoration: const InputDecoration(labelText: 'Code from the customer', helperText: 'The 4 digits shown in their app'),
              keyboardType: TextInputType.number,
              maxLength: 4,
              inputFormatters: [FilteringTextInputFormatter.digitsOnly],
            ),
            if (d.cashToCollect > 0)
              Padding(
                padding: const EdgeInsets.only(bottom: 12),
                child: TextField(key: const Key('cash'), controller: _cash, onChanged: (_) => setState(() {}), decoration: InputDecoration(labelText: 'Cash collected (₹)', helperText: _cashNote, helperStyle: TextStyle(color: context.pal.error, fontWeight: FontWeight.w700)), keyboardType: const TextInputType.numberWithOptions(decimal: true)),
              ),
            FilledButton(
              key: const Key('deliver'),
              onPressed: _busy ? null : _deliver,
              child: Text(_busy ? 'Please wait…' : 'Delivered'),
            ),
          ],
          if (!d.isDone) TextButton.icon(key: const Key('could-not'), onPressed: _busy ? null : _couldNotDeliver, icon: const Icon(Icons.report_gmailerrorred_outlined), label: const Text('Could not deliver')),
          if (d.isDone) const Padding(padding: EdgeInsets.only(top: 8), child: Text('This delivery is complete.', style: TextStyle(fontWeight: FontWeight.w800))),
          if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(_error!, key: const Key('error'), style: TextStyle(color: context.pal.error, fontWeight: FontWeight.w700))),
        ]),
      );
}

class _Block extends StatelessWidget {
  const _Block(this.title, this.children);
  final String title;
  final List<Widget> children;
  @override
  Widget build(BuildContext context) => Card(
        margin: const EdgeInsets.only(bottom: 12),
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(title, style: TextStyle(fontSize: 12, color: context.pal.muted)), const SizedBox(height: 4), ...children]),
        ),
      );
}

const _failureReasons = {
  'CustomerUnavailable': 'Customer not available',
  'WrongAddress': 'Wrong address',
  'CustomerRefused': 'Customer refused it',
  'VehicleProblem': 'Vehicle problem',
  'Other': 'Other',
};

/// Why the order could not be handed over. Returns the reason and the remark, or null when closed.
class _FailedDialog extends StatefulWidget {
  const _FailedDialog();
  @override
  State<_FailedDialog> createState() => _FailedDialogState();
}

class _FailedDialogState extends State<_FailedDialog> {
  String _reason = 'CustomerUnavailable';
  final _note = TextEditingController();
  String? _error;

  @override
  Widget build(BuildContext context) => AlertDialog(
        title: const Text('Could not deliver'),
        content: SingleChildScrollView(
          child: RadioGroup<String>(
            groupValue: _reason,
            onChanged: (value) => setState(() => _reason = value ?? _reason),
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              for (final entry in _failureReasons.entries) RadioListTile<String>(value: entry.key, title: Text(entry.value), contentPadding: EdgeInsets.zero),
              TextField(key: const Key('failed-note'), controller: _note, maxLength: 200, decoration: InputDecoration(labelText: _reason == 'Other' ? 'Remark (required)' : 'Remark (optional)', errorText: _error)),
            ]),
          ),
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(), child: const Text('Keep trying')),
          TextButton(
            key: const Key('report-failed'),
            onPressed: () {
              if (_reason == 'Other' && _note.text.trim().isEmpty) {
                setState(() => _error = 'Write what happened.');
                return;
              }
              Navigator.of(context).pop((_reason, _note.text.trim()));
            },
            child: const Text('Tell the store'),
          ),
        ],
      );
}
