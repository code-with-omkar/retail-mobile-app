import 'package:flutter/material.dart';

import 'api.dart';
import 'app.dart';
import 'app_config.dart';
import 'crash_reporting.dart';

Future<void> main() => runWithCrashReporting(_start);

void _start() {
  runApp(PartnerApp(api: HttpDeliveryApi(baseUrl: AppConfig.fromEnvironment().apiBaseUrl, tokens: SecureTokenStore())));
}
