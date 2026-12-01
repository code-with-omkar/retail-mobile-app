import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'animation_cache.dart';
import 'media_view.dart';

/// An animation, picture or video from a festival, fetched and kept on the phone, shown whole inside its space. Until it arrives, and if it
/// cannot be played, [fallback] shows.
class LoopingAnimation extends ConsumerStatefulWidget {
  const LoopingAnimation(this.url, {super.key, required this.playing, required this.fallback});
  final String url;
  final bool playing;
  final Widget fallback;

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
    return media == null ? widget.fallback : MediaPlayerView(media, widget.url, playing: widget.playing, fallback: widget.fallback);
  }
}
