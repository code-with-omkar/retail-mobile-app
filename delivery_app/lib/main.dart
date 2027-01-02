import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';

import 'api.dart';
import 'app.dart';
import 'app_config.dart';
import 'crash_reporting.dart';
import 'push.dart';
import 'service.dart';

Future<void> main() => runWithCrashReporting(_start);

Future<void> _start() async {
  WidgetsFlutterBinding.ensureInitialized();
  final push = await FirebasePush.start();
  if (kReleaseMode) ErrorWidget.builder = (_) => const BrokenPart();
  final api = HttpDeliveryApi(baseUrl: AppConfig.fromEnvironment().apiBaseUrl, tokens: SecureTokenStore());
  runApp(PartnerApp(api: api, push: push, status: api.appStatus, recheck: api.maintenanceSeen));
}
