import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../data/repositories/festival_repository.dart';
import '../festival/festival_widgets.dart';
import 'looping_animation.dart';

/// An animation, picture or video from the portal filling its space on its own colour. [fallback] (the ordinary picture or card) shows until
/// it arrives, if it cannot be played, and for good when the customer switched animations off or the phone reduces motion. [overlay] (a title)
/// is drawn over the media only once it is playing.
class MediaSlot extends ConsumerWidget {
  const MediaSlot(this.file, {super.key, required this.fallback, this.overlay});
  final FestivalAnimationFile file;
  final Widget fallback;
  final Widget? overlay;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    if (!festivalMotionAllowed(context, ref)) return fallback;
    return ColoredBox(
      color: file.color ?? Colors.transparent,
      child: LoopingAnimation(file.url, playing: true, fallback: fallback, overlay: overlay),
    );
  }
}
