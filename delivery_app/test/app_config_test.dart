import 'package:flutter_test/flutter_test.dart';
import 'package:quickcart_delivery/app_config.dart';

void main() {
  AppConfig make(String env, String url) => AppConfig.resolve(envName: env, baseUrl: url);

  test('a development build may leave the address out', () {
    expect(make('dev', '').apiBaseUrl, AppConfig.localUrl);
    expect(make('dev', 'http://192.168.1.5:5067/').apiBaseUrl, 'http://192.168.1.5:5067');
    expect(AppConfig.fromEnvironment().env, AppEnv.dev);
  });

  test('a staging or production build must name a real server', () {
    expect(() => make('staging', ''), throwsStateError);
    expect(() => make('prod', '  '), throwsStateError);
    expect(() => make('staging', 'http://localhost:5067'), throwsStateError);
    expect(() => make('prod', 'https://127.0.0.1'), throwsStateError);
    expect(make('staging', 'https://uat.example.test').apiBaseUrl, 'https://uat.example.test');
  });

  test('production needs https', () {
    expect(() => make('prod', 'http://api.example.test'), throwsStateError);
    expect(make('prod', 'https://api.example.test').env, AppEnv.prod);
  });

  test('nonsense is refused', () {
    expect(() => make('live', ''), throwsArgumentError);
    expect(() => make('dev', 'api.example.test'), throwsArgumentError);
    expect(() => make('dev', 'ftp://api.example.test'), throwsArgumentError);
  });
}
