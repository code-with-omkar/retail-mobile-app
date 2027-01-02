import 'dart:async';

import 'package:flutter/material.dart';
import 'package:lucide_icons_flutter/lucide_icons.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';

/// A full-width bar counting down to the end of a sale: days (when there are any), hours, minutes and seconds. Nothing once it has ended.
class SaleCountdown extends StatefulWidget {
  const SaleCountdown({
    super.key,
    required this.endsAt,
    this.title,
    this.background = Pal.ink,
    this.ink = Colors.white,
    this.padding = EdgeInsets.zero,
    this.onTap,
  });
  final DateTime endsAt;

  /// What is on sale, after "Sale ends in".
  final String? title;
  final Color background, ink;

  /// Space around the bar; none is taken when the sale has ended.
  final EdgeInsets padding;
  final VoidCallback? onTap;

  @override
  State<SaleCountdown> createState() => _SaleCountdownState();
}

class _SaleCountdownState extends State<SaleCountdown> {
  late final Timer _timer = Timer.periodic(const Duration(seconds: 1), (_) {
    if (mounted) setState(() {});
  });

  @override
  void initState() {
    super.initState();
    _timer; // starts it
  }

  @override
  void dispose() {
    _timer.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final left = widget.endsAt.difference(DateTime.now());
    if (left.inSeconds <= 0) return const SizedBox.shrink();
    String two(int n) => n.toString().padLeft(2, '0');
    final parts = [
      if (left.inDays > 0) context.tr('{n}d', {'n': '${left.inDays}'}),
      two(left.inHours % 24),
      two(left.inMinutes % 60),
      two(left.inSeconds % 60),
    ];
    final label = context.tr('Sale ends in');
    final title = widget.title;
    return Padding(
      padding: widget.padding,
      child: Semantics(
        button: widget.onTap != null,
        label: '$label ${parts.join(':')}${title == null ? '' : ' · $title'}',
        excludeSemantics: true,
        child: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: widget.onTap,
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
            decoration: BoxDecoration(color: widget.background, borderRadius: BorderRadius.circular(QC.rCard)),
            child: Row(
              children: [
                Icon(LucideIcons.timer, size: 20, color: widget.ink),
                const SizedBox(width: 8),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(label, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: widget.ink, fontSize: 13, fontWeight: FontWeight.w900)),
                      if (title != null)
                        Text(title, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: widget.ink, fontSize: 11, fontWeight: FontWeight.w600)),
                    ],
                  ),
                ),
                const SizedBox(width: 8),
                for (final (i, part) in parts.indexed) ...[
                  if (i > 0) Text(':', style: TextStyle(color: widget.ink, fontWeight: FontWeight.w900)),
                  Container(
                    margin: const EdgeInsets.symmetric(horizontal: 2),
                    padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 4),
                    decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(8)),
                    child: Text(part, style: const TextStyle(color: Pal.ink, fontSize: 14, fontWeight: FontWeight.w900, fontFeatures: [FontFeature.tabularFigures()])),
                  ),
                ],
              ],
            ),
          ),
        ),
      ),
    );
  }
}
