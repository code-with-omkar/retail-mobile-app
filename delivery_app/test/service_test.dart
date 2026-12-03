import 'dart:io';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_delivery/api.dart';
import 'package:quickcart_delivery/service.dart';

Future<void> _show(WidgetTester tester, AppStatus status) async {
  await tester.pumpWidget(MaterialApp(home: ServiceGate(check: () async => status, open: (_) async => true, child: const Text('deliveries'))));
  await tester.pump();
}

void main() {
  test('appVersion is the version in pubspec.yaml', () {
    final line = File('pubspec.yaml').readAsLinesSync().firstWhere((l) => l.startsWith('version:'));
    expect(line.split(':').last.trim().split('+').first, appVersion);
  });

  test('no connection, unavailable and server errors read differently', () {
    expect(ApiError.words(null, DioExceptionType.connectionError, null), startsWith('No internet'));
    expect(ApiError.words(503, DioExceptionType.badResponse, null), contains('unavailable'));
    expect(ApiError.words(500, DioExceptionType.badResponse, {'message': 'An unexpected error occurred.'}), contains('our side'));
    expect(ApiError.words(503, DioExceptionType.badResponse, {'reason': 'Maintenance', 'message': 'Back at 6.'}), 'Back at 6.');
  });

  testWidgets('maintenance and a required update cover the app', (tester) async {
    await _show(tester, const AppStatus(maintenance: true));
    expect(find.text('We will be back soon'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());

    await _show(tester, const AppStatus(minVersion: '99.0.0'));
    expect(find.text('Update required'), findsOneWidget);
  });
}
