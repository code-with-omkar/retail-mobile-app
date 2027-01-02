import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

/// The delivery app's look: the same "Electric Yellow" design as the customer app (white page, light-grey cards, ink text, one
/// yellow action colour) in a light and a dark theme. Colours come from [Pal]; read them with `context.pal`, never hardcode them.
class Pal extends ThemeExtension<Pal> {
  const Pal({required this.dark, required this.page, required this.card, required this.onCard, required this.muted, required this.border, required this.error, required this.accent, required this.success, required this.onSuccess});

  static const yellow = Color(0xFFFFD400);
  static const ink = Color(0xFF141118);

  final bool dark;
  final Color page, card, onCard, muted, border, error, accent, success, onSuccess;

  static const light = Pal(
    dark: false,
    page: Colors.white,
    card: Color(0xFFF5F5F7),
    onCard: ink,
    muted: Color(0xFF62606E),
    border: Color(0xFFECECF0),
    error: Color(0xFFC42F1D),
    accent: Color(0xFF4B22C9),
    success: Color(0xFF14A44D),
    onSuccess: Colors.white,
  );

  static const darkPal = Pal(
    dark: true,
    page: Color(0xFF0E0D12),
    card: Color(0xFF1B1A21),
    onCard: Colors.white,
    muted: Color(0xFFA9A6B5),
    border: Color(0xFF2E2C38),
    error: Color(0xFFFF8A7A),
    accent: Color(0xFFB9A8FF),
    success: Color(0xFF7BE3A0),
    onSuccess: ink,
  );

  @override
  Pal copyWith() => this;
  @override
  Pal lerp(ThemeExtension<Pal>? other, double t) => t < .5 ? this : (other as Pal? ?? this);
}

extension PalContext on BuildContext {
  Pal get pal => Theme.of(this).extension<Pal>()!;
}

class QC {
  static const displayFont = 'Bricolage', bodyFont = 'PlusJakartaSans';
  static const rCard = 16.0, rField = 14.0;

  /// A heading style (Bricolage, 800).
  static TextStyle display(double size, {Color? color}) => TextStyle(fontFamily: displayFont, fontSize: size, fontWeight: FontWeight.w800, color: color, letterSpacing: -size * .02);

  static ThemeData theme(Brightness b) {
    final pal = b == Brightness.dark ? Pal.darkPal : Pal.light;
    OutlineInputBorder border(Color c, [double w = 0]) => OutlineInputBorder(borderRadius: BorderRadius.circular(rField), borderSide: w == 0 ? BorderSide.none : BorderSide(color: c, width: w));
    return ThemeData(
      useMaterial3: true,
      brightness: b,
      fontFamily: bodyFont,
      extensions: [pal],
      colorScheme: ColorScheme.fromSeed(seedColor: Pal.yellow, brightness: b).copyWith(primary: pal.dark ? Pal.yellow : Pal.ink, onPrimary: pal.dark ? Pal.ink : Colors.white, secondary: Pal.yellow, surface: pal.card, onSurface: pal.onCard, error: pal.error),
      scaffoldBackgroundColor: pal.page,
      canvasColor: pal.page,
      textTheme: ThemeData(brightness: b, fontFamily: bodyFont).textTheme.apply(bodyColor: pal.onCard, displayColor: pal.onCard),
      appBarTheme: AppBarTheme(
        backgroundColor: pal.page,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        scrolledUnderElevation: 0,
        centerTitle: false,
        foregroundColor: pal.onCard,
        titleTextStyle: display(20, color: pal.onCard),
        iconTheme: IconThemeData(color: pal.onCard),
        systemOverlayStyle: SystemUiOverlayStyle(
          statusBarColor: Colors.transparent,
          statusBarIconBrightness: pal.dark ? Brightness.light : Brightness.dark,
          statusBarBrightness: pal.dark ? Brightness.dark : Brightness.light,
        ),
      ),
      cardTheme: CardThemeData(color: pal.card, elevation: 0, margin: EdgeInsets.zero, shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(rCard), side: BorderSide(color: pal.border))),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: Pal.yellow,
          foregroundColor: Pal.ink,
          disabledBackgroundColor: pal.card,
          minimumSize: const Size.fromHeight(52),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(26)),
          textStyle: const TextStyle(fontFamily: bodyFont, fontWeight: FontWeight.w800, fontSize: 16),
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          foregroundColor: pal.onCard,
          minimumSize: const Size.fromHeight(52),
          side: BorderSide(color: pal.border, width: 1.5),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(26)),
          textStyle: const TextStyle(fontFamily: bodyFont, fontWeight: FontWeight.w800, fontSize: 16),
        ),
      ),
      textButtonTheme: TextButtonThemeData(style: TextButton.styleFrom(foregroundColor: pal.dark ? Pal.yellow : Pal.ink, textStyle: const TextStyle(fontFamily: bodyFont, fontWeight: FontWeight.w800))),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: pal.card,
        contentPadding: const EdgeInsets.symmetric(vertical: 18, horizontal: 20),
        hintStyle: TextStyle(color: pal.muted),
        labelStyle: TextStyle(color: pal.muted),
        border: border(Colors.transparent),
        enabledBorder: border(Colors.transparent),
        focusedBorder: border(Pal.yellow, 2),
        errorBorder: border(pal.error, 2),
        focusedErrorBorder: border(pal.error, 2),
        errorStyle: TextStyle(color: pal.error, fontWeight: FontWeight.bold),
      ),
      textSelectionTheme: const TextSelectionThemeData(cursorColor: Pal.yellow),
      dividerTheme: DividerThemeData(color: pal.border, space: 1, thickness: 1),
      snackBarTheme: SnackBarThemeData(backgroundColor: Pal.ink, contentTextStyle: const TextStyle(color: Colors.white), behavior: SnackBarBehavior.floating, shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16))),
      progressIndicatorTheme: const ProgressIndicatorThemeData(color: Pal.yellow),
    );
  }
}
