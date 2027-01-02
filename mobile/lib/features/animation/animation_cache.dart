import 'package:flutter/foundation.dart';
import 'package:flutter_cache_manager/flutter_cache_manager.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// A file kept on the phone: its bytes, and where it is (a video is played from its file).
class KeptMedia {
  const KeptMedia(this.bytes, {this.path});
  final Uint8List bytes;
  final String? path;
}

/// Animation, picture and video files kept on the phone. Every answer is "the file, or null": a missing one only means the festival's own
/// picture shows instead.
abstract class AnimationCache {
  /// Only what is already on the phone; never uses the connection.
  Future<KeptMedia?> cached(String url);

  /// From the phone, or downloaded and kept.
  Future<KeptMedia?> fetch(String url);
}

class FileAnimationCache implements AnimationCache {
  @override
  Future<KeptMedia?> cached(String url) async {
    try {
      final kept = await DefaultCacheManager().getFileFromCache(url);
      return kept == null ? null : KeptMedia(await kept.file.readAsBytes(), path: kept.file.path);
    } catch (e) {
      debugPrint('Reading a kept file failed: $e');
      return null;
    }
  }

  @override
  Future<KeptMedia?> fetch(String url) async {
    try {
      final file = await DefaultCacheManager().getSingleFile(url);
      return KeptMedia(await file.readAsBytes(), path: file.path);
    } catch (e) {
      debugPrint('Fetching a file failed: $e');
      return null;
    }
  }
}

/// Tests replace this.
final animationCacheProvider = Provider<AnimationCache>((ref) => FileAnimationCache());
