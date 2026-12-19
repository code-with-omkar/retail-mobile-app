import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_customer/core/theme.dart';
import 'package:quickcart_customer/data/providers.dart';
import 'package:quickcart_customer/data/repositories/suggestion_repository.dart';
import 'package:quickcart_customer/features/suggestions/suggestion_screen.dart';

class _Fake implements SuggestionRepository {
  final sent = <String>[];

  @override
  Future<void> send(String text) async => sent.add(text);
}

void main() {
  testWidgets('a suggestion is sent once it has a few words, then the box is cleared', (tester) async {
    final repo = _Fake();
    await tester.pumpWidget(ProviderScope(overrides: [suggestionRepositoryProvider.overrideWithValue(repo)], child: MaterialApp(theme: QC.theme(Brightness.light), home: const SuggestionScreen())));

    await tester.enterText(find.byKey(const Key('suggestion-text')), 'hi');
    await tester.tap(find.text('Send suggestion'));
    await tester.pump();
    expect(repo.sent, isEmpty);
    expect(find.text('Write at least a few words.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('suggestion-text')), '  Add a dark mode  ');
    await tester.tap(find.text('Send suggestion'));
    await tester.pumpAndSettle();
    expect(repo.sent, ['Add a dark mode']);
    expect(find.text('Thank you! We have received your suggestion.'), findsOneWidget);
    expect(tester.widget<TextField>(find.byType(TextField)).controller!.text, isEmpty);
  });
}
