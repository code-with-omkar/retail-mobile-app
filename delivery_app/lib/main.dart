import 'package:flutter/material.dart';

import 'api.dart';
import 'app.dart';
import 'app_config.dart';
import 'crash_reporting.dart';
import 'push.dart';

Future<void> main() => runWithCrashReporting(_start);

Future<void> _start() async {
  WidgetsFlutterBinding.ensureInitialized();
  final push = await FirebasePush.start();
  runApp(PartnerApp(api: HttpDeliveryApi(baseUrl: AppConfig.fromEnvironment().apiBaseUrl, tokens: SecureTokenStore()), push: push));
}
