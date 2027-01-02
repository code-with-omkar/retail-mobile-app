import 'dart:io';

import 'package:flutter/material.dart';
import 'package:lottie/lottie.dart';
import 'package:video_player/video_player.dart';

import 'animation_cache.dart';

enum MediaKind { lottie, picture, video }

/// What a file is, from its address (the server names each file by its real type).
MediaKind? mediaKindOf(String url) {
  final end = url.split('?').first.toLowerCase();
  if (end.endsWith('.json')) return MediaKind.lottie;
  if (end.endsWith('.mp4')) return MediaKind.video;
  if (['.gif', '.png', '.jpg', '.jpeg', '.webp'].any(end.endsWith)) return MediaKind.picture;
  return null;
}

/// A kept animation, picture or video shown whole inside its space. [fallback] shows when it cannot be played. It stands still when
/// [playing] is false and on a tab that is not in front. [onLength] is told how long a Lottie file or a video lasts.
class MediaPlayerView extends StatelessWidget {
  const MediaPlayerView(this.media, this.url, {super.key, required this.playing, this.loop = true, required this.fallback, this.onLength});
  final KeptMedia media;
  final String url;
  final bool playing, loop;
  final Widget fallback;
  final void Function(Duration length)? onLength;

  @override
  Widget build(BuildContext context) {
    final active = playing && TickerMode.valuesOf(context).enabled;
    return ExcludeSemantics(
      child: switch (mediaKindOf(url)) {
        MediaKind.lottie => RepaintBoundary(
            child: Lottie.memory(
              media.bytes,
              key: const Key('media-lottie'),
              fit: BoxFit.contain,
              width: double.infinity,
              repeat: loop,
              animate: active,
              onLoaded: (loaded) => onLength?.call(loaded.duration),
              errorBuilder: (_, _, _) => fallback,
            ),
          ),
        // GIF and WebP move by themselves; they freeze while the tab is away.
        MediaKind.picture => TickerMode(
            enabled: active,
            child: Image.memory(media.bytes, key: const Key('media-picture'), fit: BoxFit.contain, width: double.infinity, gaplessPlayback: true, errorBuilder: (_, _, _) => fallback),
          ),
        MediaKind.video => media.path == null ? fallback : _Video(media.path!, active: active, loop: loop, fallback: fallback, onLength: onLength),
        null => fallback,
      },
    );
  }
}

class _Video extends StatefulWidget {
  const _Video(this.path, {required this.active, required this.loop, required this.fallback, this.onLength});
  final String path;
  final bool active, loop;
  final Widget fallback;
  final void Function(Duration length)? onLength;

  @override
  State<_Video> createState() => _VideoState();
}

class _VideoState extends State<_Video> {
  late final VideoPlayerController _controller = VideoPlayerController.file(File(widget.path), videoPlayerOptions: VideoPlayerOptions(mixWithOthers: true));
  var _ready = false, _failed = false;

  @override
  void initState() {
    super.initState();
    _controller.initialize().then((_) async {
      if (!mounted) return;
      await _controller.setVolume(0); // a welcome never makes a sound
      await _controller.setLooping(widget.loop);
      widget.onLength?.call(_controller.value.duration);
      setState(() => _ready = true);
      if (widget.active) await _controller.play();
    }).catchError((_) {
      if (mounted) setState(() => _failed = true);
    });
  }

  @override
  void didUpdateWidget(_Video old) {
    super.didUpdateWidget(old);
    if (!_ready || old.active == widget.active) return;
    widget.active ? _controller.play() : _controller.pause();
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (_failed) return widget.fallback;
    if (!_ready) return const SizedBox.shrink();
    final size = _controller.value.size;
    return SizedBox.expand(
      child: FittedBox(fit: BoxFit.contain, child: SizedBox(width: size.width, height: size.height, child: VideoPlayer(_controller))),
    );
  }
}
