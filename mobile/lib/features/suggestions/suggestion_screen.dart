import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/l10n.dart';
import '../../core/theme.dart';
import '../../core/widgets.dart';
import '../../data/api/api_exception.dart';
import '../../data/providers.dart';

/// Suggest an improvement: one box to write in. The administrator reads what is sent in the portal.
class SuggestionScreen extends ConsumerStatefulWidget {
  const SuggestionScreen({super.key});

  @override
  ConsumerState<SuggestionScreen> createState() => _SuggestionScreenState();
}

class _SuggestionScreenState extends ConsumerState<SuggestionScreen> {
  final _text = TextEditingController();
  bool _busy = false;
  bool _sent = false;
  String? _error;

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    final typed = _text.text.trim();
    if (_busy) return;
    if (typed.length < 5) {
      setState(() => _error = context.tr('Write at least a few words.'));
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await ref.read(suggestionRepositoryProvider).send(typed);
      if (!mounted) return;
      _text.clear();
      setState(() => _sent = true);
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _error = e is NetworkException || e is TimeoutApiException ? context.tr(e.userMessageKey) : context.tr(e.message));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return AppScaffold(
      appBar: appTopBar(context, context.tr('Suggest an improvement')),
      body: ListView(
        padding: const EdgeInsets.fromLTRB(QC.gutter, 8, QC.gutter, 24),
        children: [
          Surface(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(context.tr('What would make the app better for you?'), style: TextStyle(color: p.onCard, fontSize: 16, fontWeight: FontWeight.w900)),
                const SizedBox(height: 12),
                TextField(
                  key: const Key('suggestion-text'),
                  controller: _text,
                  minLines: 5,
                  maxLines: 10,
                  maxLength: 1000,
                  textCapitalization: TextCapitalization.sentences,
                  style: TextStyle(color: p.onCard),
                  onChanged: (_) {
                    if (!_sent && _error == null) return;
                    setState(() {
                      _sent = false;
                      _error = null;
                    });
                  },
                  decoration: InputDecoration(hintText: context.tr('Write your idea here'), errorText: _error, errorMaxLines: 3),
                ),
                const SizedBox(height: 8),
                PillButton(_busy ? context.tr('Sending…') : context.tr('Send suggestion'), onPressed: _busy ? null : _send),
                if (_sent) ...[
                  const SizedBox(height: 12),
                  Text(context.tr('Thank you! We have received your suggestion.'), textAlign: TextAlign.center, style: TextStyle(color: p.onCard, fontWeight: FontWeight.w800)),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}
