/// Which environment this build is for and where its server is. Both are set when the app is built (see docs/CONFIGURATION.md).
enum AppEnv { dev, staging, prod }

class AppConfig {
  const AppConfig({required this.env, required this.apiBaseUrl});
  final AppEnv env;
  final String apiBaseUrl;

  /// A USB phone reaches this with `adb reverse tcp:5067 tcp:5067`.
  static const localUrl = 'http://localhost:5067';

  static AppConfig fromEnvironment() => resolve(
        envName: const String.fromEnvironment('APP_ENV', defaultValue: 'dev'),
        baseUrl: const String.fromEnvironment('API_BASE_URL'),
      );

  /// A development build may leave the address out. A staging or production build must name its server, and production must use https,
  /// so a build for testers can never silently point at a developer's computer.
  static AppConfig resolve({required String envName, required String baseUrl}) {
    final env = AppEnv.values.firstWhere((e) => e.name == envName, orElse: () => throw ArgumentError.value(envName, 'APP_ENV', 'must be dev, staging or prod'));
    var url = baseUrl.trim();
    if (url.isEmpty) {
      if (env != AppEnv.dev) throw StateError('API_BASE_URL is required for the ${env.name} environment');
      url = localUrl;
    }
    final uri = Uri.tryParse(url);
    if (uri == null || !(uri.isScheme('http') || uri.isScheme('https')) || uri.host.isEmpty) {
      throw ArgumentError.value(url, 'API_BASE_URL', 'must be an absolute http(s) URL');
    }
    if (env != AppEnv.dev && (uri.host == 'localhost' || uri.host == '127.0.0.1')) {
      throw StateError('The ${env.name} environment cannot use a local address');
    }
    if (env == AppEnv.prod && !uri.isScheme('https')) throw StateError('The prod environment requires an https API_BASE_URL');
    return AppConfig(env: env, apiBaseUrl: url.endsWith('/') ? url.substring(0, url.length - 1) : url);
  }
}
