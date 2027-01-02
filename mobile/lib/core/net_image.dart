import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';

/// A picture from the server, kept on the phone. It appears quickly: the package's own fades take over a second.
class NetImage extends StatelessWidget {
  const NetImage({
    super.key,
    required this.imageUrl,
    this.fit = BoxFit.cover,
    this.width,
    this.height,
    this.memCacheWidth,
    this.placeholder,
    this.errorWidget,
  });
  final String imageUrl;
  final BoxFit fit;
  final double? width, height;

  /// Decode no wider than this, in device pixels.
  final int? memCacheWidth;
  final Widget Function(BuildContext, String)? placeholder;
  final Widget Function(BuildContext, String, Object)? errorWidget;

  static const _fade = Duration(milliseconds: 120);

  @override
  Widget build(BuildContext context) => CachedNetworkImage(
    imageUrl: imageUrl,
    fit: fit,
    width: width,
    height: height,
    memCacheWidth: memCacheWidth,
    placeholder: placeholder,
    errorWidget: errorWidget,
    fadeInDuration: _fade,
    fadeOutDuration: _fade,
  );
}
