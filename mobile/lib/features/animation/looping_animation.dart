import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'animation_cache.dart';
import 'media_view.dart';

/// An animation, picture or video from a festival, fetched and kept on the phone, shown whole inside its space. Until it arrives, and if it
/// cannot be played, [fallback] shows.
class LoopingAnimation extends ConsumerStatefulWidget {
  const LoopingAnimation(this.url, {super.key, required this.playing, required this.fallback, this.overlay});
  final String url;
  final bool playing;
  final Widget fallback;

  /// Drawn over the media once it is showing (not over the fallback).
  final Widget? overlay;

  @override
  ConsumerState<LoopingAnimation> createState() => _LoopingAnimationState();
}

class _LoopingAnimationState extends ConsumerState<LoopingAnimation> {
  KeptMedia? _media;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(LoopingAnimation old) {
    super.didUpdateWidget(old);
    if (old.url != widget.url) {
      _media = null;
      _load();
    }
  }

  Future<void> _load() async {
    final url = widget.url;
    final media = await ref.read(animationCacheProvider).fetch(url);
    if (mounted && url == widget.url) setState(() => _media = media);
  }

  @override
  Widget build(BuildContext context) {
    final media = _media;
    if (media == null) return widget.fallback;
    final player = MediaPlayerView(media, widget.url, playing: widget.playing, fallback: widget.fallback);
    final overlay = widget.overlay;
    return overlay == null ? player : Stack(fit: StackFit.expand, children: [player, overlay]);
  }
}
