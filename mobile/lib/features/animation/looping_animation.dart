import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:lottie/lottie.dart';

import 'animation_cache.dart';

/// A Lottie animation shown whole inside its space. Until it arrives, and if it cannot be played, [fallback] shows. It pauses by itself
/// on a tab that is not in front, and stands still when [playing] is false.
class LoopingAnimation extends ConsumerStatefulWidget {
  const LoopingAnimation(this.url, {super.key, required this.playing, required this.fallback});
  final String url;
  final bool playing;
  final Widget fallback;

  @override
  ConsumerState<LoopingAnimation> createState() => _LoopingAnimationState();
}

class _LoopingAnimationState extends ConsumerState<LoopingAnimation> {
  Uint8List? _bytes;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(LoopingAnimation old) {
    super.didUpdateWidget(old);
    if (old.url != widget.url) {
      _bytes = null;
      _load();
    }
  }

  Future<void> _load() async {
    final url = widget.url;
    final bytes = await ref.read(animationCacheProvider).fetch(url);
    if (mounted && url == widget.url) setState(() => _bytes = bytes);
  }

  @override
  Widget build(BuildContext context) {
    final bytes = _bytes;
    if (bytes == null) return widget.fallback;
    return ExcludeSemantics(
      child: RepaintBoundary(
        child: Lottie.memory(bytes, fit: BoxFit.contain, animate: widget.playing, errorBuilder: (_, _, _) => widget.fallback),
      ),
    );
  }
}
