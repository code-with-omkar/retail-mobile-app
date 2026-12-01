import 'package:flutter/foundation.dart';
import 'package:flutter_cache_manager/flutter_cache_manager.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// Animation files kept on the phone. Every answer is "the bytes, or null": a missing animation only means the picture shows instead.
abstract class AnimationCache {
  /// Only what is already on the phone; never uses the connection.
  Future<Uint8List?> cached(String url);

  /// From the phone, or downloaded and kept.
  Future<Uint8List?> fetch(String url);
}

class FileAnimationCache implements AnimationCache {
  @override
  Future<Uint8List?> cached(String url) async {
    try {
      final kept = await DefaultCacheManager().getFileFromCache(url);
      return kept == null ? null : await kept.file.readAsBytes();
    } catch (e) {
      debugPrint('Reading a kept animation failed: $e');
      return null;
    }
  }

  @override
  Future<Uint8List?> fetch(String url) async {
    try {
      return await (await DefaultCacheManager().getSingleFile(url)).readAsBytes();
    } catch (e) {
      debugPrint('Fetching an animation failed: $e');
      return null;
    }
  }
}

/// Tests replace this.
final animationCacheProvider = Provider<AnimationCache>((ref) => FileAnimationCache());
