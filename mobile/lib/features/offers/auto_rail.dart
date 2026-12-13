import 'dart:async';

import 'package:flutter/material.dart';

/// How long each offer stays before the row moves on.
const offerSlideEvery = Duration(seconds: 4);

/// A row of cards that moves to the next one by itself and starts again after the last. It waits while a finger is on it, while another
/// screen covers it, and stays still when the phone asks for no animations or uses a screen reader.
class AutoRail extends StatefulWidget {
  const AutoRail({super.key, required this.widths, required this.itemBuilder, this.gap = 12, this.padding = 0, this.onShow});

  /// The width of each card, in order.
  final List<double> widths;
  final IndexedWidgetBuilder itemBuilder;
  final double gap, padding;

  /// Told which card is at the front, as the row moves by itself or by hand.
  final ValueChanged<int>? onShow;

  @override
  State<AutoRail> createState() => _AutoRailState();
}

class _AutoRailState extends State<AutoRail> {
  final _scroll = ScrollController();
  Timer? _timer;
  int _front = 0;

  @override
  void initState() {
    super.initState();
    _scroll.addListener(_watch);
    // A row drawn afresh starts at its first card.
    if (widget.onShow != null) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) widget.onShow!(_front);
      });
    }
    _start();
  }

  @override
  void dispose() {
    _timer?.cancel();
    _scroll.dispose();
    super.dispose();
  }

  void _start() {
    _timer?.cancel();
    _timer = Timer.periodic(offerSlideEvery, (_) => _next());
  }

  void _next() {
    if (!mounted || !_scroll.hasClients || widget.widths.length < 2) return;
    final media = MediaQuery.of(context);
    if (media.disableAnimations || media.accessibleNavigation) return;
    if (!TickerMode.valuesOf(context).enabled || !(ModalRoute.of(context)?.isCurrent ?? true)) return;
    final end = _scroll.position.maxScrollExtent;
    if (end <= 0) return;
    var target = 0.0;
    if (_scroll.offset < end - 1) {
      // The start of the first card still ahead.
      var start = 0.0;
      for (final width in widget.widths) {
        if (start > _scroll.offset + 1) break;
        start += width + widget.gap;
      }
      target = start.clamp(0.0, end);
    }
    _scroll.animateTo(target, duration: const Duration(milliseconds: 450), curve: Curves.easeInOut);
  }

  bool _snapping = false;

  /// Moves to the card whose start is nearest, unless the row is already there.
  void _snap() {
    if (!mounted || !_scroll.hasClients || widget.widths.length < 2) return;
    final end = _scroll.position.maxScrollExtent;
    if (end <= 0) return;
    var best = 0.0, start = 0.0, gap = double.infinity;
    for (final width in widget.widths) {
      final distance = (start.clamp(0.0, end) - _scroll.offset).abs();
      if (distance < gap) {
        gap = distance;
        best = start.clamp(0.0, end);
      }
      start += width + widget.gap;
    }
    if (gap < 1) return;
    _snapping = true;
    _scroll.animateTo(best, duration: const Duration(milliseconds: 250), curve: Curves.easeOut).whenComplete(() => _snapping = false);
  }

  void _watch() {
    if (widget.onShow == null || !_scroll.hasClients) return;
    // The card whose start is nearest the left edge; at the very end it is the last one.
    var front = widget.widths.length - 1;
    if (_scroll.offset < _scroll.position.maxScrollExtent - 1) {
      var start = 0.0;
      for (var i = 0; i < widget.widths.length; i++) {
        if (_scroll.offset < start + widget.widths[i] / 2) {
          front = i;
          break;
        }
        start += widget.widths[i] + widget.gap;
      }
    }
    if (front == _front) return;
    _front = front;
    widget.onShow!(front);
  }

  @override
  Widget build(BuildContext context) => Listener(
    onPointerDown: (_) => _timer?.cancel(),
    onPointerUp: (_) => _start(),
    onPointerCancel: (_) => _start(),
    // A swipe by hand ends on the nearest card, so the card in front (and the colour that follows it) is always clear.
    child: NotificationListener<ScrollEndNotification>(
      onNotification: (note) {
        if (_snapping) return false;
        // After this notification is delivered, so the row is at rest.
        WidgetsBinding.instance.addPostFrameCallback((_) => _snap());
        return false;
      },
      child: ListView.separated(
      controller: _scroll,
      scrollDirection: Axis.horizontal,
      padding: EdgeInsets.symmetric(horizontal: widget.padding),
      itemCount: widget.widths.length,
      separatorBuilder: (_, _) => SizedBox(width: widget.gap),
      itemBuilder: widget.itemBuilder,
    ),
    ),
  );
}
