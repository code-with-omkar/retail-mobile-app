import 'dart:async';

import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:lottie/lottie.dart';

import '../../core/l10n.dart';
import '../../core/prefs.dart';
import '../../core/theme.dart';
import '../../data/repositories/offers_repository.dart';
import '../animation/animation_cache.dart';
import '../festival/festival.dart';
import '../festival/festival_widgets.dart';
import '../notifications/push_registration.dart';
import '../offers/festival_card.dart';
import 'welcome_store.dart';

/// How long the welcome screen stays before it closes by itself.
const welcomeDuration = Duration(seconds: 3);

/// `--dart-define=WELCOME_EVERY_TIME=true` shows the welcome screen at every start instead of once a day, for testing. Leave it off otherwise.
const welcomeEveryTime = bool.fromEnvironment('WELCOME_EVERY_TIME');

/// Tests replace these.
final welcomeEveryTimeProvider = Provider<bool>((ref) => welcomeEveryTime);

/// Completes once the first picture is really on the screen. Starting the app can take longer than the welcome screen stays, so the
/// countdown must not begin before the customer can see it.
final welcomeVisibleProvider = Provider<Future<void> Function()>((ref) => () => WidgetsBinding.instance.waitUntilFirstFrameRasterized);

/// With an animation the screen stays for the length of the animation, within these.
const welcomeLongest = Duration(seconds: 6);

/// What to welcome the customer with: today's festival, otherwise a featured offer.
sealed class Welcome {
  const Welcome();
  String get id;
  FestivalAnimationFile? get animation;
}

class FestivalWelcome extends Welcome {
  const FestivalWelcome(this.festival);
  final Festival festival;
  @override
  String get id => 'festival:${festival.id}';
  @override
  FestivalAnimationFile? get animation => festival.welcomeAnimation;
}

class OfferWelcome extends Welcome {
  const OfferWelcome(this.offer);
  final Offer offer;
  @override
  String get id => 'offer:${offer.id}';
  @override
  FestivalAnimationFile? get animation => offer.welcomeAnimation;
}

/// Chooses from what the phone already holds, so the app never waits for the connection.
Welcome? chooseWelcome(WidgetRef ref, DateTime now) {
  final store = WelcomeStore(ref.read(sharedPrefsProvider));
  final festival = ref.read(activeFestivalProvider);
  Welcome? chosen;
  if (festival != null && festival.showOnWelcome) {
    chosen = FestivalWelcome(festival);
  } else if (store.offer(now) case final offer?) {
    chosen = OfferWelcome(offer);
  }
  if (chosen == null) return null;
  return !ref.read(welcomeEveryTimeProvider) && store.seen(chosen.id, now) ? null : chosen;
}

/// Lays the welcome screen over the app when it starts, then gets out of the way.
class WelcomeGate extends ConsumerStatefulWidget {
  const WelcomeGate({super.key, required this.child, required this.onOpenOffer});
  final Widget child;
  final void Function(String offerId) onOpenOffer;

  @override
  ConsumerState<WelcomeGate> createState() => _WelcomeGateState();
}

class _WelcomeGateState extends ConsumerState<WelcomeGate> {
  Welcome? _welcome;
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    final now = ref.read(festivalClockProvider)();
    _welcome = chooseWelcome(ref, now);
    final welcome = _welcome;
    if (welcome == null) return;
    unawaited(_countDownOnceVisible());
    unawaited(_showUnlessANotificationOpenedTheApp(welcome, now));
  }

  var _visible = false;
  Uint8List? _animation;

  Future<void> _countDownOnceVisible() async {
    await ref.read(welcomeVisibleProvider)();
    // Only an animation already on the phone is used: the welcome never waits for the connection.
    final file = _welcome?.animation;
    final wanted = mounted && ref.read(festivalAnimationProvider) && !MediaQuery.of(context).disableAnimations;
    final bytes = file != null && wanted ? await ref.read(animationCacheProvider).cached(file.url) : null;
    if (!mounted || _welcome == null) return;
    setState(() {
      _animation = bytes;
      _visible = true;
    });
    _timer = Timer(welcomeDuration, _close);
  }

  /// A longer animation is given its time, up to [welcomeLongest].
  void _lasts(Duration length) {
    if (!mounted || _welcome == null || length <= welcomeDuration) return;
    _timer?.cancel();
    _timer = Timer(length > welcomeLongest ? welcomeLongest : length, _close);
  }

  /// A tap on a notification goes straight to what it is about.
  Future<void> _showUnlessANotificationOpenedTheApp(Welcome welcome, DateTime now) async {
    var tapped = false;
    try {
      tapped = await ref.read(pushClientProvider).openedBy() != null;
    } catch (_) {
      // Without an answer it was an ordinary start.
    }
    if (!mounted) return;
    if (tapped) {
      _close();
    } else {
      await WelcomeStore(ref.read(sharedPrefsProvider)).markSeen(welcome.id, now);
    }
  }

  void _close() {
    _timer?.cancel();
    if (mounted && _welcome != null) setState(() => _welcome = null);
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final welcome = _welcome;
    return Stack(
      children: [
        // Home loads underneath, so it is ready when the welcome closes.
        ExcludeSemantics(excluding: welcome != null, child: widget.child),
        if (welcome != null)
          Positioned.fill(
            child: WelcomeSplash(
              welcome,
              visible: _visible,
              animation: _animation,
              onAnimationLength: _lasts,
              onClose: _close,
              onOpenOffer: (id) {
                _close();
                widget.onOpenOffer(id);
              },
            ),
          ),
      ],
    );
  }
}

class WelcomeSplash extends ConsumerWidget {
  const WelcomeSplash(this.welcome, {super.key, required this.onClose, required this.onOpenOffer, this.visible = true, this.animation, this.onAnimationLength});
  final Welcome welcome;

  /// False until the screen can be seen: the entrance waits for it.
  final bool visible;

  /// The animation file when there is one on the phone to play.
  final Uint8List? animation;
  final void Function(Duration length)? onAnimationLength;
  final VoidCallback onClose;
  final void Function(String offerId) onOpenOffer;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    // The customer's switch in Profile, and the phone's reduce-motion setting: the screen then stands still.
    final moving = festivalMotionAllowed(context, ref);
    final (theme, picture, title, line) = switch (welcome) {
      FestivalWelcome(:final festival) => (themeOfFestival(festival), festival.imageUrl, festival.titleIn(context.isMarathi), festival.lineIn(context.isMarathi)),
      OfferWelcome(:final offer) => (
          themeOfOffer(offer),
          offer.imageUrl ?? offer.festival?.imageUrl,
          offer.titleIn(context.isMarathi),
          offer.bodyIn(context.isMarathi),
        ),
    };
    final bytes = animation;
    final painted = bytes == null ? null : welcome.animation?.color;
    final background = painted ?? theme?.bg ?? const Color(0xFF141118);
    final ink = painted != null ? readableOn(painted) : theme?.ink ?? Colors.white;
    final button = theme?.ctaBg ?? const Color(0xFFFFD400);
    final buttonInk = theme?.ctaInk ?? const Color(0xFF141118);
    final percent = switch (welcome) { OfferWelcome(:final offer) => offer.discountPercent, _ => 0 };

    final words = <Widget>[
        if (percent > 0) ...[
          Text(context.tr('{n}% OFF', {'n': '$percent'}), textAlign: TextAlign.center, style: QC.display(48, color: ink, height: 1.05)),
          const SizedBox(height: 8),
        ],
        Text(title, textAlign: TextAlign.center, style: QC.display(32, color: ink, height: 1.1)),
        if (line != null && line.isNotEmpty) ...[
          const SizedBox(height: 10),
          Text(line, textAlign: TextAlign.center, maxLines: 3, overflow: TextOverflow.ellipsis, style: TextStyle(color: ink.withValues(alpha: .9), fontSize: 15, height: 1.35)),
        ],
        const SizedBox(height: 24),
        FilledButton(
          key: const Key('welcome-action'),
          style: FilledButton.styleFrom(backgroundColor: button, foregroundColor: buttonInk, minimumSize: const Size(200, 48)),
          onPressed: () => switch (welcome) { OfferWelcome(:final offer) => onOpenOffer(offer.id), FestivalWelcome() => onClose() },
          child: Text(context.tr(welcome is OfferWelcome ? 'View offer' : 'Start shopping'), style: const TextStyle(fontWeight: FontWeight.w800)),
        ),
    ];
    final content = Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        if (picture != null)
          ClipRRect(
            borderRadius: BorderRadius.circular(QC.rCard),
            child: AspectRatio(aspectRatio: 700 / 352, child: CachedNetworkImage(imageUrl: picture, fit: BoxFit.cover, errorWidget: (_, _, _) => ColoredBox(color: background))),
          )
        else if (theme != null && theme.key != 'custom')
          ExcludeSemantics(child: SizedBox(width: 160, height: 160, child: CustomPaint(painter: FestivalMotifPainter(theme)))),
        const SizedBox(height: 24),
        ...words,
      ],
    );
    // The animation takes the room above the words and is shown whole; the colour around it fills the rest.
    final animated = bytes == null
        ? null
        : Padding(
            padding: const EdgeInsets.fromLTRB(28, 44, 28, 24),
            child: Column(
              children: [
                Expanded(
                  child: ExcludeSemantics(
                    child: Lottie.memory(
                      bytes,
                      key: const Key('welcome-animation'),
                      fit: BoxFit.contain,
                      width: double.infinity,
                      repeat: false,
                      animate: visible,
                      onLoaded: (loaded) => onAnimationLength?.call(loaded.duration),
                      errorBuilder: (_, _, _) => const SizedBox.shrink(),
                    ),
                  ),
                ),
                const SizedBox(height: 16),
                ...words,
              ],
            ),
          );

    final dark = ink == Colors.white;
    return AnnotatedRegion<SystemUiOverlayStyle>(
      value: (dark ? SystemUiOverlayStyle.light : SystemUiOverlayStyle.dark).copyWith(statusBarColor: Colors.transparent, systemNavigationBarColor: Colors.transparent),
      child: Material(
      key: const Key('welcome'),
      child: DecoratedBox(
        // Around an animation the colour is flat, so its edges do not show.
        decoration: BoxDecoration(
          color: painted,
          gradient: painted != null ? null : LinearGradient(colors: [background, Color.lerp(background, Colors.black, .22)!], begin: Alignment.topLeft, end: Alignment.bottomRight),
        ),
        child: Stack(
          children: [
            if (welcome is FestivalWelcome && animated == null) const Positioned.fill(child: FestivalParticles()),
            if (animated != null) SafeArea(child: animated) else SafeArea(
              child: Center(
                child: SingleChildScrollView(
                  padding: const EdgeInsets.all(28),
                  child: moving
                      // Rises into place and fades in.
                      ? TweenAnimationBuilder<double>(
                          tween: Tween(begin: 0, end: visible ? 1 : 0),
                          duration: const Duration(milliseconds: 700),
                          curve: Curves.easeOutCubic,
                          builder: (_, t, child) => Opacity(opacity: t, child: Transform.translate(offset: Offset(0, 40 * (1 - t)), child: child)),
                          child: content,
                        )
                      : content,
                ),
              ),
            ),
            SafeArea(
              child: Align(
                alignment: Alignment.topRight,
                child: TextButton(
                  key: const Key('welcome-skip'),
                  onPressed: onClose,
                  child: Text(context.tr('Skip'), style: TextStyle(color: ink, fontWeight: FontWeight.w800)),
                ),
              ),
            ),
          ],
        ),
      ),
    ),
    );
  }
}
