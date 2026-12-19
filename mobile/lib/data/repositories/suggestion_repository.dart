import '../api/api_client.dart';

/// The suggestion box (`api/customer/suggestions`). A refusal is an ApiException whose message is the server's sentence.
abstract class SuggestionRepository {
  Future<void> send(String text);
}

class ApiSuggestionRepository implements SuggestionRepository {
  ApiSuggestionRepository(this._api);
  final ApiClient _api;

  @override
  Future<void> send(String text) => _api.post('/api/customer/suggestions', body: {'text': text}, parse: (_) {});
}

/// Offline development and previews: nothing is sent.
class LocalSuggestionRepository implements SuggestionRepository {
  @override
  Future<void> send(String text) async {}
}
