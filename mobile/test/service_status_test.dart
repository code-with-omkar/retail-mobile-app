import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/core/service_status.dart';
import 'package:quickcart_customer/core/theme.dart';
import 'package:quickcart_customer/core/widgets.dart';
import 'package:quickcart_customer/data/api/api_exception.dart';
import 'package:quickcart_customer/features/service/service_gate.dart';

Future<ServiceHealth> _show(WidgetTester tester, {AppStatus? status, Widget child = const Scaffold(body: Text('shop'))}) async {
  final health = ServiceHealth();
  await tester.pumpWidget(ProviderScope(
    overrides: [serviceHealthProvider.overrideWithValue(health), appStatusSourceProvider.overrideWithValue(() async => status)],
    child: MaterialApp(theme: QC.theme(Brightness.light), home: ServiceGate(child: child)),
  ));
  await tester.pumpAndSettle();
  return health;
}

void main() {
  test('appVersion is the version in pubspec.yaml', () {
    final line = File('pubspec.yaml').readAsLinesSync().firstWhere((l) => l.startsWith('version:'));
    expect(line.split(':').last.trim().split('+').first, appVersion);
  });

  test('versions compare by number, not by letters', () {
    expect(compareVersions('1.9.0', '1.10.0'), lessThan(0));
    expect(compareVersions('1.0', '1.0.0+7'), 0);
    expect(const AppStatus(minVersion: '1.0.1').updateRequired('1.0.0'), isTrue);
    expect(const AppStatus(latestVersion: '1.0.0').updateAvailable('1.0.0'), isFalse);
  });

  testWidgets('an old version must update', (tester) async {
    await _show(tester, status: const AppStatus(minVersion: '99.0.0', storeUrl: 'https://play.example/app'));
    expect(find.text('Update required'), findsOneWidget);
    expect(find.text('Update now'), findsOneWidget);
  });

  testWidgets('a newer version is offered and can be put off', (tester) async {
    await _show(tester, status: const AppStatus(latestVersion: '99.0.0'));
    expect(find.text('A new version is available.'), findsOneWidget);
    await tester.tap(find.text('Later'));
    await tester.pumpAndSettle();
    expect(find.text('A new version is available.'), findsNothing);
  });

  testWidgets('maintenance and offline show, and go when the server answers again', (tester) async {
    final health = await _show(tester);
    expect(find.text('We will be back soon'), findsNothing);

    health.inMaintenance('Back at 6 pm.');
    await tester.pumpAndSettle();
    expect(find.text('Back at 6 pm.'), findsOneWidget);

    health.unreachable();
    await tester.pumpAndSettle();
    expect(find.text('No internet connection'), findsOneWidget);

    health.reached();
    await tester.pumpAndSettle();
    expect(find.text('No internet connection'), findsNothing);
    expect(find.text('We will be back soon'), findsNothing);
    expect(find.text('shop'), findsOneWidget);
  });

  testWidgets('each failure has its own heading', (tester) async {
    for (final (error, title) in <(Object, String)>[
      (const NetworkException('x'), 'No internet connection'),
      (const NotFoundException('x'), 'Not found'),
      (const ServerException('x', statusCode: 500), 'Server error'),
      (const ServerException('x', statusCode: 503), 'Service unavailable'),
    ]) {
      await tester.pumpWidget(MaterialApp(theme: QC.theme(Brightness.light), home: Scaffold(body: ErrorState(error: error, onRetry: () {}))));
      expect(find.text(title), findsOneWidget);
    }
  });
}
