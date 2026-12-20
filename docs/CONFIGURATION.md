# QuickCart configuration

Change behaviour between development, testing (UAT) and production **by configuration only**.

**Rule for every change:** anything that exists for development or testing is a setting with a safe default, and is added to this file in the same change.

Last updated 30 November 2026.

## 1. Choosing the environment

| Part | Setting | Values |
|---|---|---|
| API | `ASPNETCORE_ENVIRONMENT` | `Development`, `Uat` (or any other name), `Production` |
| Customer app (at build) | `--dart-define=APP_ENV=` | `dev`, `staging`, `prod` |

The API treats every name except `Development` as a hosted server. Only `Production` adds the stricter checks marked below.

### What `Development` switches on by itself

These follow the environment name; they have no separate switch yet.

| Behaviour | Development | Any hosted server |
|---|---|---|
| Sample accounts get passwords from `Authentication:Development*Password` | Yes | No |
| Phone sign-in (`Otp:Sender`, section 4) | `Log` unless set | `Off` unless set; `Log` is refused |
| Email written to the log (`Email:Mode=Log`) | Allowed | Not allowed |
| Swagger and OpenAPI pages | On | Off |
| Browser access from any website | Yes | Only `Cors:AllowedOrigins` |
| HTTPS redirect and HSTS | Off | On |

## 2. How to set an API setting

On a server use environment variables or the host's secret store; replace `:` with `__`, for example `Bootstrap__Administrator__Email`. On a development computer use .NET user secrets. **Never put passwords or keys in `appsettings*.json` or any file in source control.**

Restart the API after a change.

## 3. First administrator of a new server (M1)

| Setting | Default | Development | UAT | Production |
|---|---|---|---|---|
| `Bootstrap:Administrator:Enabled` | `true` | any | `true` for the first start | `true` for the first start, then `false` |
| `Bootstrap:Administrator:Email` | none | not needed | administrator's email | administrator's email |
| `Bootstrap:Administrator:Password` (secret) | none | not needed | temporary password | temporary password |
| `Bootstrap:Administrator:FirstName`, `LastName` | `Application`, `Administrator` | optional | optional | optional |
| `Bootstrap:Administrator:RequirePasswordChange` | `true` | `false` allowed | `true`; `false` for quick resets | must be `true` |
| `Bootstrap:Administrator:MinPasswordLength` | `12` (8 to 128) | `8` allowed | `12` | at least `12` |
| `Bootstrap:Administrator:OrganizationId` | `Registration:OrganizationId`, else the only active one | not needed | only with several organizations | same |

- It does nothing without an email and password, or while an administrator of the organization can already sign in.
- In `Production`, a weaker value together with an email or password stops the start.
- Remove the email and password after the first sign-in.
- Steps: `deploy/iis/README.md`.

### Sample accounts that come with a new database (M6)

| Setting | Default | Development | UAT and production |
|---|---|---|---|
| `Bootstrap:SampleAccounts:Disable` | `false` | `false`, so the sample sign-ins keep working | `true` once your own administrator can sign in |

### Starter festivals

Puts Christmas, New Year, Makar Sankranti, Republic Day and Holi (2026-27) into the festival calendar when the API starts. Festivals already over, and ones the calendar already has (same name and year), are not touched.

| Setting | Default | Development | UAT | Production |
|---|---|---|---|---|
| `Bootstrap:Festivals:Enabled` | `false` | `true` once | `true` for the first start, then `false` (a deleted festival would come back) | same |
| `Bootstrap:Festivals:Publish` | `false` (added as drafts) | `true` to see them on the phone | `false`; check the dates, then publish | `false` |
| `Bootstrap:Festivals:OrganizationId` | `Registration:OrganizationId`, else the only active one | not needed | only with several organizations | same |

It switches off (never deletes) the eight seeded accounts that still have an `@example.test` email or none. While no other administrator
can sign in it does nothing. Switching the setting back does not switch accounts on again: use **Users** in the portal.

## 4. Phone sign-in (M2)

| `Otp:Sender` | What happens | Where |
|---|---|---|
| empty (default) | `Log` in Development, `Off` on a server | everywhere |
| `Off` | Phone sign-in and number verification are refused; the app shows email sign-in only | everywhere; **use for UAT** |
| `Log` | The code is written to the API log; no message is sent | Development only |
| `Msg91` | The API makes the code and MSG91 texts it; needs `Otp:Msg91:*` and DLT registration | when an account exists |
| `Msg91Widget` | The app sends and checks the code with the MSG91 OTP widget; the API checks the access token. Needs a customer app built on or after 30 November 2026 | UAT and production |

### MSG91 OTP widget (`Otp:Msg91Widget:`)

| Setting | Secret? | Value |
|---|---|---|
| `WidgetId` | No (sent to the app) | The widget's ID from the MSG91 dashboard |
| `TokenAuth` | Sent to the app | The widget token generated and enabled in the dashboard. Never the auth key |
| `AuthKey` | **Yes, server only** | The MSG91 account auth key |

QuickCart uses its own widget, named `QuickCart`; the other widgets and tokens in the account belong to other apps and are left alone.

**Allowed server addresses:** MSG91 can limit an auth key to listed IP addresses. Each server that runs the API (this computer, the UAT server, production) must be allowed for the key, under **Authkey** in the MSG91 dashboard; otherwise MSG91 answers code 418 and every code is refused. A home connection's address can change.

All three are required with `Msg91Widget`. In the MSG91 widget settings: Mobile Integration on, captcha off, 6-digit code, and sending limits
(codes are sent straight from the app, so the API's hourly limit does not apply to sending). A token is accepted once, and only for the number
MSG91 reports for it.

- The customer app asks `GET /api/auth/options`, so switching needs only an API restart, not a new app build.
- With `Off`, an account that was created by phone only cannot sign in.

## 5. Development-only sample passwords

| Setting | Account |
|---|---|
| `Authentication:DevelopmentAdminPassword` | `admin` |
| `Authentication:DevelopmentStoreManagerPassword` | `storemanager` |
| `Authentication:DevelopmentStoreEmployeePassword` | `storeemployee` |
| `Authentication:DevelopmentDeliveryPartnerPassword` | `deliverypartner` |

Read only in `Development`, and only for accounts that have no password yet.

## 6. Other API settings

| Setting | Default | Development | UAT and production |
|---|---|---|---|
| `ConnectionStrings:QuickCommerceDb` (secret) | none | local database | server database |
| `Jwt:SigningKey` (secret), `Jwt:Issuer`, `Jwt:Audience` | issuer and audience in `appsettings.json` | development key | own long random key |
| `Account:ResetCodeKey` (secret, 32+ characters) | none | development value | own value |
| `Email:Mode`, `Host`, `Port`, `UseSsl`, `From`, `UserName`, password | `Smtp`, no host | `Log` | `Smtp` with a real server |
| `Otp:CodeKey` (secret) | uses `Account:ResetCodeKey` | not needed | optional own value |
| `Google:ClientIds` | none | optional | only with Google sign-in |
| `Payments:Enabled`, `KeyId`, `KeySecret`, `WebhookSecret` | `false` | Razorpay test keys | test keys in UAT, live keys in production |
| `Push:Mode` | `Off` | `Off`, or `Log` to write messages to the log | `Firebase` (`Log` is **refused in Production**) |
| `Push:FirebaseKey:KeyFile` (secret file) | empty | needed for `Firebase` | path of the service account key, outside the application; see `docs/PUSH_NOTIFICATIONS.md` |
| `Push:ImageBaseUrl` | empty (no pictures in push) | `http://localhost:5067` (the phone reaches it through `adb reverse`) | the public address of the API, for example `https://api.yourshop.in`; offer pictures are sent as `<this>/media/...` |
| `Push:AccentColor` | `#FFD400` | as is | the colour behind the small notification icon |
| `Push:PollSeconds`, `Push:MaxAgeMinutes` | `10` (2 to 300), `30` (1 to 1440) | as is | as is |
| `android/app/google-services.json` (each app) | absent: push off | optional | needed for push |
| `Festivals:UpcomingDays` | `30` (1 to 180) | as is | as is |
| `Festivals:AllStaffCanChooseTheme` | `false` (store managers and administrators only) | as is | client decision (UAT plan, decision 5) |
| `Festivals:PreviewDate` | empty | a date `yyyy-MM-dd` to see a festival early | UAT: allowed for testing; **refused in Production** |
| `Orders:PlatformAdminCanOperate` | `false` | `true` to let the platform administrator act on orders | UAT: `true` (client decision); production: choose. The portal hides the buttons when off |
| `Pricing:DeliveryFee`, `HandlingFee`, `FreeDeliveryThreshold` | 25, 5, 199 | as is | business values |
| `RateLimits:Auth:*` | see `appsettings.json` | may be raised for testing | defaults |
| `Cors:AllowedOrigins` | none | not needed | portal address |
| `Proxy:KnownProxies` | none | not needed | load balancer address, if any |
| `Media:RootPath` | `media` in the application folder | not needed | folder outside the application |
| `Registration:OrganizationId` | none | not needed | only with several organizations |
| `Caching:RedisConnectionString` | none | not needed | not needed for one server |
| `Sentry:Dsn` | none (off) | off | optional |

### Turning on Google sign-in

Nothing in the code changes. The button appears on Sign in, Log in and Create account once the app has a client id.

1. Firebase console, project of `google-services.json`: Authentication, Sign-in method, enable **Google** (this makes the Web client).
2. Project settings, customer Android app: add the **SHA-1** of each signing certificate (debug, release, and the one Play signs with). Debug: `keytool -list -v -keystore %USERPROFILE%.androiddebug.keystore -alias androiddebugkey`.
3. API: set `Google:ClientIds:0` to the **Web** client id (user-secrets in development) and restart.
4. App: build with `--dart-define=GOOGLE_SERVER_CLIENT_ID=<web client id>`.

### Automatic delivery offers (20 Dec 2026)

A ready order is offered to the nearest free delivery partner who is on duty, then the next, until someone accepts. **Off by default**: nothing is offered and stores give orders to partners by name exactly as before. Saved in the database, so changing it needs no restart and no new build.

| Where | Setting | Default | Meaning |
|---|---|---|---|
| Portal → Settings → Delivery dispatch (administrators) | On/off | **off** | Switches automatic offers on |
| same | Partner to store, up to (km) | 5 | A partner farther than this (straight line) from the store is not asked |
| same | Store to customer, up to (km) | 8 | An order going farther is not offered; the store gives it to a partner by name |
| same | Time to accept (seconds) | 45 | Then the next nearest partner is asked (10 to 600) |
| same | Orders at a time | 3 | A partner already carrying this many is not asked |

- **Duty and position:** the delivery app has an **On duty** switch. Going on needs the phone's location. While on duty the app sends its position about every shareEvery (default 30 s, while the app is open); a position older than 5 minutes is ignored. Off duty, or signing out, means no offers. Only the latest position is kept.
- **Partners:** any active delivery partner of the business can be offered any store's order. A partner's own store does not limit it.
- **Order of asking:** nearest to the store first; a partner who declined, ran out of time or was asked before is not asked again for that order. When nobody is left the order stays Ready, and the store can still give it by name.
- **Push:** the offer sends a push, "New delivery offer", when push is on (section Push). The offer list also refreshes by itself every few seconds.
- **API:** `GET/PUT /api/admin/dispatch-settings` (administrators); partners use `GET/PUT /api/delivery/duty`, `PUT /api/delivery/duty/location`, `GET /api/delivery/offers`, `POST /api/delivery/offers/{id}/accept` and `/decline`.
- **Server:** a background service checks every 5 seconds. It does nothing while the setting is off.

### Delivery partner sign-in by mobile code or Google (Dec 2026)

The delivery app's sign-in page has **Sign in with mobile OTP** and **Sign in with Google** under the password form. Password sign-in stays.

- **Who can sign in:** only a delivery partner an administrator already added in the portal (Users). Nothing is created at sign-in. A number or Gmail that matches no partner is refused.
- **OTP:** matches the partner's **Mobile number** (Users form). It uses the same `Otp:Sender` setting as the customer app (section 4), so with `Msg91Widget` the app sends the code through the MSG91 widget and the API checks the token (`/api/auth/delivery/otp/widget`); with `Log` the code is written to the API log (development only); with `Off` the button is refused.
- **Google:** matches the partner's **email** to the Google account. The API checks the token against `Google:ClientIds` (the same Web client id as the customer app). Build the delivery app with `--dart-define=GOOGLE_SERVER_CLIENT_ID=<web client id>` (it can sit in `config/*.local.json`).
- **Firebase:** add the SHA-1 of each signing certificate (debug, release, Play) to the **delivery** Android app `com.quickcart.quickcart_delivery` in the same Firebase project (Project settings, Your apps, QuickCart Delivery). Development: the debug SHA-1 was added on 19 Dec 2026.
- **Temporary password:** a partner who signs in by OTP or Google is not asked to change a temporary password.

Development (Firebase project `quickcart-f5f5f`, Google sign-in enabled, debug SHA-1 added 4 Dec 2026): Web client id `605360978986-1dt308e0b6n9epah1c68br70dlcs7539.apps.googleusercontent.com` (public, not a secret). Release and Play signing SHA-1 are still to be added.

## 7. Apps and portal

| Part | Setting | Development | UAT and production |
|---|---|---|---|
| Customer app | `API_BASE_URL` | local default | HTTPS address (required) |
| Customer app | `USE_SEED_DATA` | optional | off. A real build opens on the sign-in page and nothing opens signed out (no guest browsing). With `USE_SEED_DATA` on (offline demo, no server) guests can browse and only checkout and the account pages ask for a sign-in |
| Customer app | `DEFAULT_LAT`, `DEFAULT_LNG` | optional | business area |
| Customer app | `SENTRY_DSN`, `GOOGLE_SERVER_CLIENT_ID` | off | optional |
| Customer app | `TERMS_URL`, `PRIVACY_URL` | not set: links hidden | the published `https` pages (drafts in `docs/legal/`) |
| Customer app | `WELCOME_EVERY_TIME` | the welcome screen shows at every fresh start of the app (default `true`, 12 Dec); build with `--dart-define=WELCOME_EVERY_TIME=false` for once a day for each festival or offer | `true` |
| Customer app | `OTP_SHOW_PROVIDER_REASON` | off (default). With `--dart-define=OTP_SHOW_PROVIDER_REASON=true` the code screen adds the code service's own reason (for example "otp not match") under the error, to find out why a code is refused. For testing only | off |
| Admin portal → Marketing → Referral | friend's bonus, referrer's bonus, minimum order, days a coupon lasts, on/off | what a referral gives (13 Dec). Saved in the database, so changing it needs no build. **Off until an administrator saves it.** | off |
| Customer app | `SENTRY_ENVIRONMENT`, `SENTRY_TEST_EVENT` | off | see Crash reporting below |
| Customer app | `MAPS_API_KEY` in `android/local.properties` (secret) | optional | restricted key |
| Customer app | `android/key.properties`; `RELEASE_REQUIRE_SIGNING=true` | not needed | required for release builds |
| Delivery app | `APP_ENV` | `dev` (default) | `staging` for UAT, `prod` for production |
| Delivery app | `API_BASE_URL` | optional; `http://localhost:5067` | required, not local; `prod` needs https (`config/*.local.json`) |
| Delivery app | `SENTRY_DSN` | off | optional |
| Delivery app | `SENTRY_ENVIRONMENT`, `SENTRY_TEST_EVENT` | off | see Crash reporting below |
| Delivery app | `android/key.properties`; `RELEASE_REQUIRE_SIGNING=true` | not needed | required for builds given to others |
| Portal | `app-config.js`: `window.__API_BASE_URL__` | empty (uses `http://localhost:5000/api`) | set with `deploy/portal/Set-PortalApiAddress.ps1`; empty means `/api` on the portal's own site |

App values are fixed when the app is built: change them and build again. The portal address is different: change `app-config.js` on the server, no new build (steps in `deploy/portal/README.md`). The API must also list the portal in `Cors:AllowedOrigins`.

### Crash reporting (both apps)

Nothing is sent until the app is built with a Sentry key (DSN). Reports carry the error and its stack, never the signed-in person, screenshots or the trail of taps; email addresses, phone numbers and request values inside error texts are blanked.

| Value | Meaning | Default |
|---|---|---|
| `SENTRY_DSN` | The project's key from Sentry (Project settings, Client Keys). One project per app keeps them apart. | empty: off |
| `SENTRY_ENVIRONMENT` | A label to filter by, for example `uat` | delivery app: `APP_ENV`; customer app: Sentry's own (`production` for release builds) |
| `SENTRY_TEST_EVENT` | `true` sends one test error ("QuickCart crash reporting test") at each start. Use for one check build only. | `false` |

Set-up: create a free account at sentry.io and a Flutter project, build once with the key and the test value, open the app, see the test error in Sentry, then build again without `SENTRY_TEST_EVENT`.

    flutter run --release --dart-define=API_BASE_URL=<address> --dart-define=SENTRY_DSN=<key> --dart-define=SENTRY_ENVIRONMENT=uat --dart-define=SENTRY_TEST_EVENT=true

The delivery app can keep these in its `config/*.local.json` file (`--dart-define-from-file`).

### API diagnostics (customer app, developers only)

Profile shows no "API diagnostics" entry unless the debug build asks for it. Release builds never show it, whatever is set.

    flutter run --dart-define=API_BASE_URL=<address> --dart-define=API_DIAGNOSTICS=true

### Maintenance and app updates

Section `AppStatus` of the API settings. A change in `appsettings.json` takes effect without a restart (environment variables need one).

| Setting | Meaning |
|---|---|
| `AppStatus:Maintenance` | `true`: every API call answers 503 and the apps and portal show "We will be back soon". Payment webhooks are refused too; the gateway sends them again later. |
| `AppStatus:Message` | Optional words to show during maintenance. |
| `AppStatus:Customer:MinVersion` / `Delivery:MinVersion` | Older app versions must update before they can be used, for example `1.2.0`. Empty: no limit. |
| `...:LatestVersion` | Older versions are offered the update and can skip it. |
| `...:StoreUrl` | The Play Store page the Update button opens. Empty: no button. |

When releasing a new app version, change `version:` in `pubspec.yaml` and `appVersion` in the app together (a test checks they match).

## 8. Not yet configurable

| Item | Today | Planned |
|---|---|---|
| Festival dates | Fixed list in the customer app; the Diwali end date was moved for testing | F1 to F4: managed in the portal |

### Home sections
Which sections show on Home (Buy again, Today's deals, Special offer, Only for you), their order, background colour, box size, rows and attached offer are set in the portal under Marketing → Home layout (administrators). One layout for every customer in every store; no setting file is involved. With nothing saved Home shows Buy again and Today's deals as before. Special offer and Only for you start off hidden. Special offer with no offer attached shows the products of every running offer in every store, each box labelled with the store that made it.

#### Sample Home layout in the dev database (for testing)
Set through the portal's Home layout page, so it can be changed there. Special offer (purple band, large boxes, 2 rows, every running offer), Only for you (yellow band, small boxes), Buy again, Today's deals.

### Offer banners on Home: width and order
Each offer has a width (full row or half row) and an order, set by an administrator in the portal's Offers page (when creating, or under the card settings of an existing offer). Banners show lowest order first, then newest. With no half banner the offers swipe as before. If any offer is half, Home lists the banners in rows: a full banner takes a row of its own, and two half banners that follow each other share a row. A half banner with no half banner next to it fills its row. Sample in the dev database: New year offer and Fresh fruit test are half (orders 2 and 3), Test offer is full (order 4).
