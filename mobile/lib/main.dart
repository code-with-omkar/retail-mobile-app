import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'app.dart';
import 'core/crash_reporting.dart';
import 'core/prefs.dart';
import 'core/push.dart';
import 'core/riverpod_config.dart';
import 'core/service_status.dart';
import 'core/widgets.dart';
import 'data/providers.dart';
import 'features/notifications/push_registration.dart';

Future<void> main() => runWithCrashReporting(_start);

Future<void> _start() async {
  WidgetsFlutterBinding.ensureInitialized();
  // Draw behind the status and navigation bars (QC.overlay makes them transparent), so there is no band of another colour at the top or bottom.
  await SystemChrome.setEnabledSystemUIMode(SystemUiMode.edgeToEdge);
  final prefs = await SharedPreferences.getInstance();
  final push = await FirebasePush.start();
  // A part of a screen that fails to draw says so, instead of the grey box of a release build.
  if (kReleaseMode) ErrorWidget.builder = (_) => const BrokenPart();
  runApp(
    ProviderScope(
      retry: noAutomaticRetry,
      overrides: [sharedPrefsProvider.overrideWithValue(prefs), pushClientProvider.overrideWithValue(push),
        appStatusSourceProvider.overrideWith(
          (ref) => () async {
            if (ref.read(appConfigProvider).useSeedData) return null;
            return ref.read(apiClientProvider).get('/api/app-status', query: {'app': 'customer'}, parse: (data) => AppStatus.fromJson(data as Map<String, dynamic>));
          },
        ),
      ],
      child: const QuickCartApp(),
    ),
  );
}
