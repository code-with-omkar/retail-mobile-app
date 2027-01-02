# QuickCart delivery partner app

## Run on a USB phone (development)

```powershell
adb reverse tcp:5067 tcp:5067
flutter run --dart-define-from-file=config/dev.json
```

## Environments

The server address is fixed when the app is built.

| `APP_ENV` | `API_BASE_URL` |
| --- | --- |
| `dev` (default) | optional; `http://localhost:5067` |
| `staging` | required, not a local address |
| `prod` | required, `https` only |

Copy `config/staging.example.json` to `config/staging.local.json` (git ignores it) and set the real address. No secrets belong in these files.

## Release build for testers

1. Once: create the upload key, copy `android/key.properties.example` to `android/key.properties` and fill it in. Neither is committed.
2. Raise `version` in `pubspec.yaml` (the number after `+` must go up each time).
3. Build; the first line makes a missing key an error instead of signing with the debug key:

```powershell
$env:RELEASE_REQUIRE_SIGNING = "true"
flutter build apk --release --dart-define-from-file=config/staging.local.json
```

The file is `build/app/outputs/flutter-apk/app-release.apk`. A phone that has a debug build installed must uninstall it first,
because the signature differs.
