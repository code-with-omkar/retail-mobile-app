import 'dart:async';

import 'package:quickcart_customer/features/festival/festival.dart';

/// Runs before every test file. The festival clock is fixed, so no test depends on today's date. Festivals come from the server (none in the
/// offline demo data); tests about festivals give their own.
Future<void> testExecutable(FutureOr<void> Function() testMain) async {
  festivalNow = () => DateTime(2026, 9, 1);
  await testMain();
}
