# Handoff: where the project stands (2026-10-26)

Read this first in a new session. Branch `mobile-app`, repo root `C:\Users\Omkar\Personal\retail-app\source`.

## Built, tested and applied (dev database is current at 33 migrations)
P7 online payment, P10 order numbers, P11 notifications, P13 store offers, P14 offer fees, P15 paid placement, P12 delivery partners (+ `delivery_app`), P16 catalogue editing/pictures/stock, P8 phone code + Google sign-in, account deletion, release readiness, P17 reports, P18 order again + saved items, P19 ratings.
- P20: offers with discounts, pictures, app-open pop-up (+ admin-set fee), offer notification opens the offer, Home banners (7 days), Your stores, Bought before.
- P21: order note and out-of-stock choice (Remove, CallMe, Replace).
- P22 A: store-own prices set by managers, original price struck through, pink corner ribbon on discounted cards.
- P22 B: admin-set commission % per store (default + overrides), fixed on each order, "Earnings by shop" in Reports (delivered orders; store keeps fees).
- Notification rule: bell only for placed, delivered, declined, cancelled and payments; accepted/packing/ready/out for delivery only update the timeline.

## Git
All committed on `mobile-app` (latest `65dd7b1`). Unpushed: `d3c1c5a` (CI fix: `LocalImageStore.cs` had been gitignored), `4b173d7`, `b625918`, `65dd7b1`. The user pushes; then read the CI result.

- P23: delivery tracking. Partner app shares its position every 20 s while out for delivery; customer sees distance and ETA only (no map). Latest position only, erased on delivery. Applied, live-checked, committed. Cases: section Q. Tests: backend 972, customer app 528, partner app 20.

- P24: the store removes or reduces items of an Accepted or Preparing order (portal: Change items). Fees stay, commission recomputed, stock NOT returned; paid online gets an automatic partial refund via the payment maintenance job (live refund needs Razorpay methods enabled); the customer sees the change on the order. Applied, live-checked, committed. Cases: section R. Backend 991, customer app 531.

## P25 replacement products (built, tested, migration not applied)
Store offers a replacement for an out-of-stock line (portal: Change items, Replace); the customer accepts or declines in the app within 5 minutes; no answer removes the item and refunds. Dearer replacements allowed for cash orders only. Migration `AddReplacementProposals` generated, **not applied**. Cases: section S. Backend 1003, customer app 535. NEXT (user asked): Google Maps; the user has created a Maps key (never print it; ask where to put it).

## P58 Today stores and access screens (portal only; not committed)

- Today shows every store as a button with its open-order count; with no earlier choice it opens the first store that has orders. A new order at another store was not visible before.
- Today with more than 10 stores: the 5 with most open orders on one row, an "All stores" button with a searchable list and the hidden open-order count.
- Roles and Permissions redrawn: coloured groups with icons, full height, no minimize/maximize there.

## UAT plan and M1, 2026-11-30

- Plan: docs/UAT_PLAN.md (committed 308adb2): release 25 Dec, coding items M1-M8, festival calendar F1-F5, S1-S6.
- M1 done, not committed: first administrator on a new server from Bootstrap:Administrator settings (FirstAdministratorSeedService; steps in deploy/iis/README.md). Server tests 1308 passed. Next: M2.
- M2 done: Otp:Sender Off/Log/Msg91 (empty = Log in Development, Off on a server); GET api/auth/options; app hides phone sign-in. M1 committed cf422ea. Next: M3.
- MSG91 widget (user created it): server done (Otp:Sender=Msg91Widget, POST api/auth/otp/widget and api/account/phone/otp/widget; 1348 tests). PENDING: app support (package sendotp_flutter_sdk 0.0.2, needs user approval), values in user-secrets, live test to confirm MSG91 response shape.
- MSG91 app support added (sendotp_flutter_sdk 0.0.2; lib/data/otp_widget_client.dart). New widget "QuickCart" created in MSG91. Waiting: user to save its id and a QuickCart token, then set Otp:Sender=Msg91Widget, restart API, live test.
- 30 Nov evening: Otp:Sender=Msg91Widget set in user-secrets, QuickCart widget + token (throttle 10/300s, block 900s), API on 5000/5067 rebuilt, app installed. Waiting for the live sign-in test. M2 + widget NOT committed.
- Live test 30 Nov: SMS and code check worked; server verify refused by MSG91 with code 418 AuthenticationFailure (auth key IP not whitelisted). User to allow the IP, then retry.
- 30 Nov: this PC's IPv4 and temporary IPv6 added to the CartApp auth key (IP security on). MSG91 check now answers 701 for a fake token = key accepted. If code 418 returns, the home address changed. Awaiting live sign-in retest.
- 30 Nov: LIVE phone sign-in through the MSG91 widget SUCCEEDED on the phone. Next: commit M2 + widget, then M3.
- User: use phone sign-in now; configure WhatsApp alerts in MSG91 later (UAT_PLAN section 6A).
- 30 Nov: M2 and MSG91 widget committed; tests server 1349, customer app 684. Next: M3 (portal server address setting).
- M3 done (not committed): portal reads public/app-config.js at start; deploy/portal (README, Set-PortalApiAddress.ps1, web.config). Next: M4 (delivery app release signing and server address).
- M3 committed bebec30. M4 done (not committed): delivery_app/lib/app_config.dart, config/*.json, release signing from android/key.properties. Owner must create the upload key. Next: M5 (platform admin order actions: user decision).
- M5 done (not committed, with M4): Orders:PlatformAdminCanOperate (default false; true in this PC's user-secrets); orders/paged returns canOperate; portal hides buttons. Next: M6 (UAT data, needs client input), M7.
- M4+M5 committed ad6794a. M6 (not committed): Bootstrap:SampleAccounts:Disable; templates docs/uat-data (client to fill by 11 Dec; *.filled.csv ignored). Next: M7.
- S1 done (not committed): core/services/new-orders.service.ts, header sound switch, phone and tablet CSS at the end of index.css. Push waits until the repo is private.
- S1 committed a148508. F1 done: FestivalsController (api/admin/festivals*, api/festivals, api/offers/festivals), migration AddFestivals (applied later, see below). Setting Festivals:PreviewDate for testing. Next: F2 portal screen.
- F2 done: portal features/festivals (route /festivals, admins), drawings moved to shared offer-card/motif.component.ts. AddFestivals applied to the dev DB on 30 Nov (backup retail-mobile-app_pre_festivals_20261130.bak); API restarted. app-confirmation-dialog/app-dialog does not compile (unused; duplicate closeOnBackdrop). Next: F3.
- F2 committed c399b43. F3 done: Campaign.FestivalId, theme sent with public offers, store managers only (Festivals:AllStaffCanChooseTheme=false, decision 5 still open with the client), portal offer form theme picker. AddCampaignFestival applied to the dev DB on 30 Nov (backup retail-mobile-app_pre_festivaloffers_20261130.bak); API restarted. Editing a festival's dates does not move offers already made. Next: F4 app.
- F3 committed 51b432e. F4 done: app reads api/offers/festivals per store, keeps the last answer (prefs festival_calendar), built-in list removed; Home header, particles and category tiles follow today's festival; offers show their festival theme; offer-driven greeting chip and glow removed. No festivals show until they are published (F5 enters them). Festivals:PreviewDate previews one on the phone. Next: F5.
- F4 committed 06a3431. F5 done (not committed): StarterFestivals (Bootstrap:Festivals Enabled/Publish, default off), checklist FV1-FV17 in docs/test-cases.md. Dev DB: Christmas published 30 Nov plus starter festivals added as drafts the same day; API restarted without the preview date. Section F complete. Next: S2.
- S2 done (30 Nov): a delivery partner serves the primary store plus any active store assignment (`User.ServesStore`, `EfDeliveryStore.PartnersOf`); portal Users form ticks several stores for partners; Orders says when a store has no partner or the list failed to load. No migration. Server tests 1377, portal 339. Live checks DP1 to DP5 not ticked.
- S3 done (30 Nov): `GET api/stock/paged` (search, carriedOnly, page, pageSize up to 100); portal Stock uses it with the shared pagination and keeps unsaved edits across pages. On the dev DB a page takes 0.1 to 0.6 s; the old full `api/stock` (kept, unused by the portal) took 15.7 s. No migration. Server tests 1378, portal 341. Live checks SK1 to SK4 not ticked.
- S4 done (30 Nov): reports, orders.csv, ratings and behaviour answer 400 with a message (not 500) for a missing date or a year outside 2000-2100 (`ReportMath.Check`). Server tests 1385. Next: S5 (needs icon/splash artwork), S6.
- S6 (30 Nov): crash reporting already existed (P36); added error-text scrubbing, `SENTRY_ENVIRONMENT` and `SENTRY_TEST_EVENT` to both apps, release builds of both checked. Waiting for a Sentry key from the user (nothing ever sent yet); checks CR1 to CR3. Apps: 691 customer tests, 37 delivery. Next: S5 (artwork).
- Push notifications (1 Dec, built, NOT committed): FCM as in MolBhav. `DeviceTokens` + `Notifications.PushedAt` (migration AddPushNotifications applied to the dev DB 1 Dec after backup retail-mobile-app_pre_push_20261201.bak; API restarted with Push:Mode Firebase, project quickcart-f5f5f, key in Personal/quickcart-secrets), `api/devices`, `PushBackgroundService` (off unless `Push:Mode`), delivery partner alert, both apps register/unregister, off without google-services.json. Setup in docs/PUSH_NOTIFICATIONS.md; google-services.json placed in both apps (source copies in ignored docs/firebase); end-to-end test: user received notifications on the phone 1 Dec. Customer app now re-reads an order when a push about it arrives and checks every 5 s on the order screen, 10 s on the list (was 15 and 30). Customer tests 694. PN1 to PN7 not ticked. Tests: server 1403, portal 341, customer 694, delivery 38. Checks PN1 to PN7.
- Welcome screen (1 Dec, built): `ShowOnWelcome` on festivals and offers (administrators only for offers; needs discount or picture), migration AddWelcomeScreen, customer app `features/welcome` (once a day, from what the phone already holds, skipped for notification taps, still when animations are off; `WELCOME_EVERY_TIME` for testing). Free for stores for now. Applied to the dev DB 1 Dec (backup retail-mobile-app_pre_welcome_20261201.bak); API running with Festivals__PreviewDate=2026-12-22; customer app installed (testing build with WELCOME_EVERY_TIME). The countdown now starts when the first frame is on screen (a slow start used it up). NOT committed. Checks WS1 to WS8.
- Lottie (1 Dec, committed 2 Dec): welcome screen and festival header, administrators only (docs/ANIMATIONS.md). `POST api/admin/festivals/animation`, migration AddAnimations applied to the dev DB 2 Dec (backup retail-mobile-app_pre_animations_20261202.bak), samples in docs/samples, portal `app-animation-field` (lottie-web light), app `lottie` + `features/animation`. Offer cards and ads later. SlotEfTests late-night failure fixed in bdf6867. Checks LT1 to LT7.
- Animation formats (2 Dec, NOT committed): the upload also takes .lottie (unpacked to .json), GIF, WebP, PNG, JPEG (2 MB) and MP4 (5 MB, video_player); decided by contents (`AnimationFiles.Accept`); app `MediaPlayerView`; no migration. Tests: server (running), portal 347, customer 704. Checks LT8 to LT10.
- 2 Dec: back to normal: API without Festivals__PreviewDate, customer app without WELCOME_EVERY_TIME. Animation formats committed ba721a6.
- Animations on ads and offer cards (2 Dec, built, NOT committed): Ad.AnimationUrl/Color and Campaign.CardAnimationUrl/Color, migration AddCardAnimations applied to the dev DB 2 Dec (backup retail-mobile-app_pre_cardanimations_20261202.bak), API restarted; portal ad form and offer Change card panel use `app-animation-field`; app `MediaSlot` (`features/animation/media_slot.dart`) in `AdBanner` and `OfferMedia` (Home rail and offer page). Tests: portal 349, app 707, server 1436 (one concurrency test failed once, passes alone). Checks LT11 to LT14.
- USER RULE: development/testing-only behaviour must be a setting, recorded in docs/CONFIGURATION.md (keep updating it with every item). M1 reworked to follow it.

## Product photos 2026-11-28 (dev database)

- 30 Unsplash photos uploaded to the products that had none; sources in docs/product-photos-review. Files live in src/QuickCommerce.Api/media (ignored by git: copy that folder when moving or restoring).
- Weaker matches to replace with own photos: Cheese Slices, Iodised Salt, Paneer, Sunflower Oil, Toor Dal. The other 5 products still link to Unsplash.

## Go live 2026-11-27 (dev database)

- Backup retail-mobile-app_pre_features1to5_20261127.bak taken and verified (SQL Server backup folder).
- Applied AddStaffPasswords, AddOrderCancellation, AddOrderIssues. APIs on 5000/5067 rebuilt from commit 7ba8525 plus one fix (not committed): complaint endpoints refused the platform administrator.
- Stock list still takes about 25 s: SQL Server waits for memory on this computer (RESOURCE_SEMAPHORE).

## P57 Portal icons, card controls and fresh buttons (portal only; built, 309 tests; not committed)

- Buttons are solid orange (no gradient, red for delete), on Reports too; menu highlight yellow; selected states orange; gradient thin scrollbar shown on hover; clearer table header and row lines.
- Header: administrators see a connection icon (checked every minute); profile shows the organization name (administrators only), never its number.
- Header: "API connected" text removed; the avatar menu has only View profile (Logout stays in the header). My profile redrawn with icons and tags.
- Buttons: flat light green (main), lavender and orange (neighbours differ), red for delete. Filters button is black with a yellow icon. Complaints has its own menu icon.
- Today: coloured boxes with icon and status word; the two cards have icon headers, status pills and icon empty states.
- Row actions and statuses are icons with tooltips; cards have minimise and maximise (Escape restores): layout/shell/decorate.ts.
- Complaints shows "No records found." on 404 (the running API predates the complaints endpoint); screens fill the height; Today boxes in one row; store cards aligned.

## P56 Missing features 1 to 5 (built, tested; THREE MIGRATIONS NOT APPLIED to the dev DB; not committed)

- Staff passwords: admin gives a temporary password (Users screen, and automatically for new staff), forced change at first sign-in; forgot/reset works for staff; portal and partner app have change and forgot screens. Migration AddStaffPasswords.
- Stores: administrator adds and edits (portal Stores screen); code, phone, location, radius, open/closed.
- Orders: store cancels an accepted order with a reason (refund, stock, coupon, slot); partner reports a failed delivery and the order returns to Ready. Migration AddOrderCancellation.
- Complaints: customer reports within 48 hours; store manager or admin approves part or all, or refuses; online refunds use the refund job, cash is marked paid by hand. Migration AddOrderIssues.
- Known limit: complaint refunds do not change commission or store earnings.
- To go live: ask first, back up, dotnet ef database update, rebuild and restart APIs (not before the migrations), rebuild both phone apps.

## P55 Colours after screenshots (built, 297 tests; not committed)

- Buttons orange (green add/save, red refuse/remove), orange scrollbars on hover, menu headings pale yellow, report figures and chart bars coloured, permission card headers neutral.
- Screens checked by headless browser screenshots (script kept only in the session scratchpad).

## P54 Portal fixes from review (built, 297 tests; not committed)

- Side menu uses the page gradient; secondary buttons blue/violet/orange instead of black; messages are bottom toasts (success hides after 6s); Minimize/Expand all is an icon with a tooltip; Notifications fills the screen.
- Roles and Permissions screens restored to the 871edea design (the table version was reverted).
- Signed-in screens not yet checked visually.

## P53 Portal Daylight Clean palette (user direction; built, 297 tests; not committed)

- Page #2A1BFF to #8A10D8, white cards everywhere, floating side menu as a see-through gradient card (user asked; not black), yellow active/selected, green add/links, ink #141118. Replaces the P52 colours.
- Portal only; signed-in screens not yet checked visually.

## P52 Portal colours and buttons (portal only; built, 297 tests; not committed)

- Background gradient around #5B16EE (index.css), white text on it; light surfaces get dark text via the generated deep-surfaces rule at the end of index.css (add new light classes there).
- Scrollbars appear on hover; menu hover is dark; buttons are gradients (gold main, purple other, red, green) and stay in one row.
- Signed-in screens not yet checked visually.

## P51 Portal look (built, tested; portal only; not committed)

- Filters hidden by default; groups can be minimised (and all at once). Electric gradient, full width, one button size, tick boxes drawn as switches, shared card loader (app-loader).
- Ads, Coupons and Offers follow the Orders layout: list with filters, New/Edit in a wide side panel; offer fees in their own panel.
- Later the same day Overview, Categories, Approvals, Placement, Roles, Permissions and Profile were given the Orders layout too (side panels for new/edit; Categories picks category and store in the left panel). Tests: portal 297. Needs a visual check after sign-in.

## P50 Split-screen filters in the portal (built, tested; NO migration; APIs restarted; not committed)

- Shared app-filter-layout (30/70): grouped lists, multi-select, counts, hide panel, clear all, remembered per screen; Filters button on narrow windows.
- Orders, Users, Stores, Delivery times, Commission, Notifications, Stock, Catalog (new category and on-sale filters), Today, Reports, Behaviour. One-store APIs keep a single store choice.
- Server: repeated status/storeId (orders), role (users), categoryId (products), with counts.
- Tests: server 1281, portal 296. Not checked visually.

## P49 Expiry alerts and portal Notifications (built, tested; NO migration; APIs restarted; not committed)

- GET api/admin/alerts: coupons, offers and ads ending within 3 days or ended in the last 3. Admin: all; store manager: offers and ads of their stores and all-store ones.
- Portal Notifications screen with unread badge; read marks are kept in the browser only.
- Tests: server 1281, portal 292.

## P48 Order rejection reasons (built, tested; MIGRATION AddOrderRejection APPLIED to the dev DB 2026-11-26 after backup; not committed)

- Rejecting needs a reason (OutOfStock, StoreClosed, TooBusy, AddressProblem, Other + remark). Who rejected is saved. Customer sees the reason, never the remark. Admin Reports: rejections by store.
- Penalty: later (user decision).
- Tests: server 1278, portal 289, app 674.
- Live 2026-11-26: backup retail-mobile-app_pre_rejection_20261126.bak, APIs restarted. Default offer fee set to 0. Ads/coupons/offers lists paged; app cart coupons swipe sideways (portal 289, app 675).

## P47 Coupon and offer themes (built, tested; MIGRATION AddCouponThemes APPLIED to the dev DB 2026-11-26 after backup; not committed)

- Coupons: design, picture, ribbon, show in cart, one-time closable pop-up, animation (confetti, sparkle, gift, balloons). Offers: ribbon and animation. Open endpoint GET api/offers/coupons?storeId=.
- Portal: new fields and phone preview. App: themed coupon cards with Apply, pop-up once per coupon per customer, animations.
- New animation = add the key in CardExtras.cs, card-extras.ts and card_extras.dart (and draw it).
- Tests: server 1269, portal 288, app 674. Backup: retail-mobile-app_pre_couponthemes_20261126.bak.

## P41 Portal redesign, batch 1 (built, tested; NO migration; not committed)
User's choices: Clean v4 light; add/edit in a side panel; server paging; foundation first. Batch 2: Orders, Catalog, Categories, Stock, Users move to the shared table with server paging. Batch 3: the rest.
- Theme: white page, dark grouped menu with line icons, v4 colours and fonts on every screen (src/index.css tokens).
- Menu: one definition (layout/shell/menu.ts) matching route roles; Stores shown to staff; routes for dashboard, products, orders, notifications now guarded; '' goes to Today. Notifications (placeholder) and the header's dead search and bell buttons are hidden.
- Shared components (not used by screens yet): app-data-table (fixed header, row index, active row), app-pagination, app-side-panel, app-file-upload, app-icon; app-select keeps its value when choices arrive later and has defaultFirst.
- Smoke test of screen endpoints as admin and manager: all load; GET api/reports without from/to returns 500 (should be 400; the screen always sends them).

## P42 Portal batch 2, first part (built, tested; NO migration; not committed)
- Light gradient over the whole screen, side menu on the same background, lighter buttons, lists scroll in their own box (one scrollbar on list screens).
- Orders: GET api/orders/paged (search, status, store, page); shared table, filters with defaults, change items in a side panel, acted-on row kept and marked.
- Users: GET api/users/paged (search, role, active, sort, page); shared table, side panel form, administrator role kept selectable.
- Stores and Overview redesigned. Still to move to the shared pieces: Catalog, Stock, Categories, then the other screens.

## P43 Portal requests, batch A (built, tested; NO migration; not committed)
User's choices: partner report is for managers; tooltips English and Marathi together; coupon animations in the customer app; bulk product upload by CSV. Batches left: B (picture on new product, CSV bulk upload with template, drag-and-drop categories), C (Overview by role with partner report; redesign Behaviour, Delivery times, Commission, Roles, Permissions), D (coupon animations in the app, expiry alerts for coupons, offers and ads).
- Default store (first by name) on Stock, Today, Reports, Behaviour, Placement; staff see only their own stores; a manager can pick among them (server: stock, today, reports, ratings, behaviour accept any assigned store; GET api/stores limited for staff).
- Stores: area filter (read from the address) and its own scroll. New upload card used on Ads, Offers and Catalog. Help tips in English and Marathi under the header and on menu entries.
- Tests: server 1268, portal 270.

## P44 Portal requests, batch B (built, tested; NO migration, no server change; not committed)
- Catalog: New product in a side panel with a picture (sent after the product is created); Bulk upload with CSV template, row checks, one-by-one create (shared/utils/csv.ts, features/products/product-import.ts, bulk-upload.component.ts). Pictures are not part of the CSV.
- Categories: card board with drag and drop (move, promote to main), add and edit in a side panel, search.
- Offers: store fees folded, searchable and filtered, scrolling. Behaviour screen redesigned.
- Portal tests 281.
- Not done yet: batch C (Overview by role with partner report; Delivery times, Commission, Roles, Permissions redesign), batch D (coupon animations, expiry alerts), Catalog and Stock on the shared table with server paging, other screens on the shared pieces, portal notifications screen.

## P45 Portal batch C, first part (built, tested; NO migration, no server change; not committed)
- Categories: two panes, the chosen store's products (GET api/catalog/products carriedOnly) dragged or picked into a category; category tree with its own drag to move. Product category change reads the product and sends it back unchanged except the category.
- New product: Marathi name and description. Delivery times and Commission use the shared table with search, filters, pages. Roles and Permissions use a soft palette and work on narrow screens.
- Portal tests 283.
- Still to do: Overview by role with delivery partner report (needs server); coupon animations in the app (needs a migration, apply only with the user's go-ahead); expiry alerts; Catalog and Stock on the shared table.

## P46 Previews and neutral access screens (built, tested; portal only; not committed)
- shared/components/phone-preview: live phone preview beside the Offers, Ads and Coupons forms (EN/Marathi for offers, pop-up, ad places, coupon in cart). Roles and Permissions have no accent colours. Portal tests 286.
- Next (asked, not built): coupon themes like offers, picture or ribbon, closable pop-up in the app, plus the earlier coupon animations; needs a migration (apply to dev DB only with the go-ahead) and a phone rebuild.

## P40 Portal sign-in and user saving fixes (built, tested; NO migration)
- Saving a user in User Master always failed with 400: the portal sends role and staff category by name and the API only read numbers. The user endpoints now read and return names (numbers still accepted). A non-staff user keeps only the primary store.
- Portal sign-in: delivery partner and customer accounts are refused on the login page with a message naming their app (nothing stored, server session closed; a saved one is dropped). Store staff land on /dashboard (they were sent to the admin-only page and saw Access Denied).
- The header greeting follows the time of day.
- Login page shows its own error message (toasts only exist inside the signed-in shell); the printed dev credentials are removed; store staff land on Today and no longer see Overview; a refused sign-in closes its session with the token.
- **Store managers work across all assigned stores** (orders list and detail, status steps, change items, replacements, giving to a partner of the order's store). Store employees stay on the primary store. Reports, stock, offers, Today, placement, ratings and behaviour still use the primary store. Portal Orders has a store filter. Tests: server 1265 (17 HTTP tests on qc_http_test), portal 256.
- Portal Orders keeps each row in place after an action (new orders on top, changed row marked); a reload sorts by status again. Portal 259 tests. The order flow was tried on the phone and portal and reported working (2026-11-26).
- Fixed: changing a user's role in User Master now adds the new role's link (before, an account moved to a role it never had was left with none). Covered by the SQL HTTP user test.

## P39 Design pass 2 and sub-categories (built, tested, not committed; NO migration; phone rebuilt with all but the chips)
- **Look**: full dark theme in the v4 style (near-black page, no gradient, soft dark tiles, white text, yellow actions; the old purple literals are gone); bottom nav and cart pill smaller (60 px capsule, 48 px tap targets kept for accessibility); a 24 px rounded page-coloured sheet overlaps the bottom of the festival hero.
- **Icons**: 184 Material icons replaced by Lucide rounded-stroke icons (package `lucide_icons_flutter`, bundled, works offline). Stars, hearts, radio buttons and the Apple mark stay Material (Lucide has no filled forms). Tests use the same icons.
- **Sub-categories**: server `GET/POST/PUT api/admin/catalog/categories` (administrator; ICategoryAdminService, CategoryRules: two levels, no loops, no repeated name among siblings, name 1-60), EfCategoryAdminStore; a main category's product list also includes its sub-categories' products (Ef and in-memory, paged catalogue only); catalogue caches of categories cleared on change (page caches expire by their own TTL). Portal **Categories** screen (add, edit, move under another, switch off; tree with product counts). App: Categories tab rail lists main categories, chips "All" + sub-categories above the products when a category has any; Home category tiles show main categories only; Category.parentId; Marathi "सर्व".
- Tests: server 1261, app 662, portal 251 (SQL test on qc_http_test passed). Cases: section AD.
- **Mistake to know about**: `dart format lib` was run once by accident and re-wrapped lines. Formatting-only files were restored from git; 25 files with real uncommitted work (and the new ad files) stay re-wrapped (same behaviour, noisy diff, 27 style-only analyzer infos such as curly braces). The project does not use dart format.

## P38 Ads, colourful order cards, more offer designs (built, tested, not committed; TWO MIGRATIONS NOT APPLIED to the dev DB: WidenOfferCardDesign and AddAds)
- **Ads** (admin-set, shown in the customer app). Server: Ad entity (place, picture, title, tap target None/Product/Category/Offer/Url, one store or all, dates, on/off, order, view and tap counters), AdRules (place known, picture must be our own upload path, https only for links, dates, title length), AdService (admin only to manage), EfAdStore (live query by place and store; counters are single-statement updates), AdsController: admin GET/POST/PUT/DELETE api/admin/ads; open to guests GET api/ads?placement=&storeId=, POST api/ads/{id}/view and /tap (rate limited like analytics). Places: home, home_middle, categories, search, cart, order, product. The picture is uploaded with the existing offer picture endpoint. Migration AddAds (table Ads, check constraints on place, target and counts).
- Portal: **Ads** screen (admin): form with place, title, store, order, dates, picture upload with preview, tap target (category and offer pickers, product search, web link), list with views, taps and tap rate, status, edit, switch on/off, delete.
- App: AdBanner(place) (3:1 picture, small Ad mark, title over it, several ads swipe with dots, one view per ad per app run, tap counted then opens product, category, offer or an https page via UrlOpener); placed on Home (top and between rows), Categories, search results, cart, order placed and order screen, product page. No ad or a failure draws nothing.
- **Order cards**: coloured band and tinted header by state, shop name first, order number and date, items and bold total, a rating row: the shop's average (count) and what the customer gave (shop and delivery stars) or a yellow Rate this order button on a delivered order. Server: the order list now carries storeRating, storeRatingCount, myStoreStars, myDeliveryStars (IOrderRatingLookup, two queries for the whole list). No migration.
- **Offer designs**: six everyday designs the admin can pick besides the eight festivals: fresh, weekend, bigsaver, combo, freeship, newin (own colours, artwork, bilingual names, SPECIAL OFFER chip; no Home greeting or product tags). Migration WidenOfferCardDesign widens the database check.
- **Product page**: a dark cart bar above Add (items and total, View cart) and a cart button with a count at the top; Added to cart offers View cart.
- Also: Profile row values align right; the Diwali window runs to 30 Nov so the look and animation show (set back to 12 Nov when no longer wanted); transparent status and navigation bars (the page colour runs behind them).
- Tests: server 1254 (SQL ones on a throwaway DB too), portal 243, app 654+ (see dashboard). To go live: ask first, back up, dotnet ef database update (WidenOfferCardDesign, AddAds), restart APIs, rebuild the phone, walk section AC of test-cases.md.
- Not done: ad scheduling by time of day, ads for a customer group, a paid-ads price list.

## P37 Clean v4 restyle of the customer app (built, tested, not committed; app only)
- From the design file https://claude.ai/artifact/DoZbGUX2mXZGGejNvKgLyN (page Clean v4 FINAL: Home, Home scrolled, Shop categories, Orders, Live tracking, Profile). The other screens (sign-in, OTP, search, detail, cart, checkout) have no v4 drawing, so they got the v4 tokens only.
- Theme (core/theme.dart): light is a white page (#FFFFFF), tiles #F5F5F7, lines #ECECF0, ink #141118, yellow #FFD400 buttons, success green #14A44D, error red #C42F1D (Pal.green and Pal.pink now hold these). Dark theme keeps its dark ground. Text on the page uses pal.onGround / mutedOnGround instead of fixed white. Fonts bundled in assets/fonts (OFL): Bricolage (headings), PlusJakartaSans (text), Mukta (Marathi). QC.display() is the heading style.
- Home: festival hero while a festival runs; section order offers, stores, Popular (rank badges), Forgot something, categories, deals tiles; slim offer strips for offers without a picture. Product tiles: picture tile with soft tint, green discount pill, yellow add button on the corner, name and size on separate lines; grids three across. Categories tab: left rail plus grid. Orders: white cards and status pills (StatusPill). Live order: arrival heading and four-step bar. Profile: header with Edit, quick cards, grouped lists. Nav capsule and cart pill sized as in the design.
- Second pass (checked on the phone with a signed-in test customer, screenshots): sign-in and login, cart, checkout, order placed, order screen, Orders, Profile, notifications and search results all follow the v4 look. Fixes from that pass: text buttons in the v4 font, shop bar as a white card with a tinted icon and a yellow Change pill, stepper minus as an ink circle, free-delivery banner as a light card, checkout Change link in ink, arriving line as a light green card, darker green for FREE and savings text, search results three across, no pink left except error red. A throwaway test customer and two test orders were made in the dev database for this check (to be deleted).
- Not done: the map half of live tracking (Google Maps key paused), sub-category chips (no data), the design's own stroke icons (Material icons used), the star rating on Orders (no rating in the order data), overlap of the hero by the white sheet.
- Tests: app 634. Walk test-cases AB. Look at sign-in, search and checkout on the phone: they were not checked on screen.

## P36 Crash reporting and order polish (built, tested, not committed; no migration)
- Crash reporting with Sentry, off until a key is set, and scrubbed so no person, request body, headers, cookies, query string or tap trail is sent. API: Sentry:Dsn (Hosting/CrashReporting.cs). Portal: window.__SENTRY_DSN__ (core/crash-reporting.ts). Both apps: --dart-define=SENTRY_DSN=... (core/crash_reporting.dart, delivery_app/lib/crash_reporting.dart). Not verified: an Android release/debug build with the sentry_flutter native parts (build the apps once before relying on it), and nothing was sent to a real Sentry project (no account yet).
- Customer app: a cancelled or declined order says what happened to the money (not charged / refund of the amount on its way, 5 to 7 working days / refunded / could not refund), in Marathi too (endedMoneyLine).
- Partner app: Delivered checks a 4-digit code and a cash amount on the phone before asking the server, and a red note shows when the cash typed is less or more than due.
- Tests: backend 1235, portal 232, partner app 27, customer app see dashboard. Walk test-cases AA.
- Not done from the same request: push notifications (needs a Firebase project and google-services.json first; the server side, device registry and sender can be built before that) and the Clean v4 restyle (large; not started). Order tracking screen: already has the timeline, ETA, partner distance and the new money line; I found no further gap without a list from you.

## P35 Multi-organization switching (built, tested, not committed; no migration)
- A platform administrator (role ApplicationAdmin only, not the ordinary Admin) can look at another organization: the portal sends header X-Organization-Id on every request; the server (AuthorizationScopeService, CurrentUserContextResolver) then answers for that organization. Anyone else sending the header, or an unknown or closed organization, gets 403.
- Read-only there: ReadOnlyInOtherOrganizationMiddleware refuses any change (not /api/auth) with 403 and logs every request made in another organization (user, home organization, other organization, method, path).
- GET api/admin/organizations (platform admin only) lists active organizations with the home and current one. Portal: OrgSwitcher at the top of the shell (only for ApplicationAdmin and only when there is more than one organization), yellow read-only banner, choice kept in browser storage and forgotten at sign-out.
- Tests: backend 1230 (plus an HTTP test with SQL that creates and removes two organizations), portal 230. Dev DB has one organization only, so walk test-cases Z after adding a second (ask me).
- Not done: a person who belongs to several organizations (staff or admin with more than one membership) and changing data in another organization.

## P34 Festival follow-ups (built, tested, not committed; no new migration)
- Admin can change the card design and picture of an existing offer: PUT api/admin/campaigns/{id}/card ({cardDesign, imageUrl}); administrator only (403), unknown design/foreign picture 400, cancelled 409. Portal: "Change card" on each offer row (design picker with preview, keep or drop the picture).
- App: products of a running festival-design offer carry a small tag on their picture (DIWALI DEAL, BAPPA SPECIAL, ...) and Home shows a Marathi greeting chip (शुभ दीपावली, ...) under the date-based festival banner. Both come from the active offers; nothing new on the server.
- Tests: backend 1229, app 624, portal 224. Walk test-cases Y13-Y17.
- Festive finish: while a festival-design offer runs, Home gets a soft wash of the festival colour at the top (FestivalGlow) and the four category tiles take the festival colour (test-cases Y18-Y19). App only.
- Still not done from the design file: whole-app Clean v4 restyle.

## P33 Offer card designs and festival card upload (built, tested, not committed; MIGRATION AddOfferCardDesign NOT applied to the dev DB)
- From the design file https://claude.ai/artifact/DoZbGUX2mXZGGejNvKgLyN (Festival offer cards): an offer can have one of eight festival card designs (diwali, ganesh, navratri, holi, sankranti, padwa, eid, christmas). The card draws the festival colours, motif, a countdown chip (from the discount end), English and Marathi festival names, the offer title as the line, and a button. No design is the plain banner as before.
- Admin only: the portal offer form has a Card design picker (Plain plus the eight) with a live preview; store staff do not see it and the API refuses a design from them (403). The existing picture upload is the festival card upload: with a design chosen, an uploaded picture replaces the built-in artwork (chip and button stay on top); best size 700 x 352 (2:1).
- Backend: Campaign.CardDesign (max 20, check constraint on the eight keys), OfferCardDesigns (keys, normalize: lower case, plain/empty = none), request/response/ActiveOffer/OfferDetail carry it (migration AddOfferCardDesign). Portal: shared app-offer-card component. App: FestivalCard widget (eight painted motifs), used in the Home offers rail (176 high) and the offer screen; Marathi strings added. Layout shrinks text instead of overflowing.
- Tests: backend 1227, app 621, portal 222. To go live: ask first, back up, dotnet ef database update (AddOfferCardDesign), restart APIs, rebuild the phone app, walk section Y of test-cases.md.
- Not in this pass (the design file also has them): festive product tag, festive category tile tint, Marathi greeting chip and the full festival takeover of Home; changing a design on an existing offer (offers cannot be edited today, only cancelled); restyling the whole app to the Clean v4 final design.

## P32 Customer behaviour analytics (built, tested, not committed; MIGRATION AddAnalytics NOT applied to the dev DB)
- Anonymous only: events carry a random session id made at each app start, never an account, phone, email or address (the server drops any detail that has 7 or more digits or an @). Steps: app_open, search, product_view, add_to_cart, cart_open, checkout_start, coupon_applied, coupon_refused (by kind), slot_chosen, order_placed (cash/online plus coupon/slot), store_chosen, out_of_service_area.
- Backend: AnalyticsEvents (raw, 90 days) and AnalyticsDaily (totals kept for good; the row with no store is the total of all stores). POST api/analytics/events (anonymous, rate limited 60/min per IP, batch of 1-25, unknown names refused). GET api/reports/behaviour (staff own store, admin one or all; at most 92 days; days older than 90 come from the daily totals). AnalyticsMaintenanceService once a day: rolls up then purges. Coupon preview now also returns a Reason kind.
- App: core/analytics.dart (batches of 20, or 15 s, or when the app goes to the background; best effort, never throws; session id in memory only), wired into home search, product, cart, checkout, coupon, delivery time, store choice. Portal: Behaviour screen (funnel bars, top searches, coupon refusals, sessions per day).
- Tests: backend 1205 (36 rules, 15 service, 7 SQL, 2 HTTP among them), app 599, portal 206. To go live: ask first, back up, dotnet ef database update (AddAnalytics), restart APIs, rebuild the phone app, walk section X of test-cases.md.
- Limits to know: anyone can post fake events (rate limited), so treat funnels as indicative; top searches and refusal reasons are only kept for 90 days.

## P31 Today screen and store alerts (built, tested, not committed; NO migration)
- GET api/store-today[?storeId] (StockManagement policy: store staff get their own store, an administrator must name one). TodayRules (pure) builds counts (open statuses whatever the day; placed/delivered/cancelled/revenue for the India day) and alerts: new order waiting 5 min (urgent 10), ready not collected 20 (urgent 40), out of stock, low stock (at or below reorder), delivery windows at 80 percent or full. Limits are fixed in code and quoted on the screen. Upcoming: open scheduled orders, soonest window first.
- Portal: Today screen (auto refresh 30 s). Tests: 23 rules + 5 service + 4 SQL + 1 HTTP matrix; portal 196. Restart the APIs to expose the route (no database step); docs/test-cases.md section W.

## E2E test (built, passing locally, new CI job not yet run on GitHub, not committed)
- mobile/test/integration/e2e_coupon_slot_test.dart: the customer app's real ApiClient/repositories against the real API + SQL: the admin (login username admin) gives one store hourly windows with capacity 1 and makes a flat coupon; a customer previews the code, lists windows, orders with both, sees the window full and the code used, is refused a second order for the full window (SlotUnavailable), cancels, and gets the window and code back; everything set up is removed again. Opt-in: --dart-define=SMOKE_API_URL=... SMOKE_ACCOUNTS=true E2E_ADMIN_PASSWORD=<dev admin password>. Run it on a throwaway DB. Login/registration are rate limited per IP, so many runs in a few minutes give 429.
- CI: new e2e job in .github/workflows/ci.yml (SQL container, dotnet ef database update, API in Development with a CI-only admin password, then only this test file; api_smoke_test.dart is NOT run in CI because it expects data only the dev DB has). Check the first run on GitHub.
- Not covered yet: on-device integration_test (9.1 stays open).

## P30 HTTP-level API tests (built, passing, not committed)
- ApiHarness (WebApplicationFactory<Program>, package Microsoft.AspNetCore.Mvc.Testing 10.0.14, `public partial class Program`) runs the real API in memory on the opt-in test SQL DB with the seeded demo users (admin, store staff, customer, delivery partner); tokens come from the app's own ISessionIssuer.
- ApiHttpTests (7): who may call the coupon, delivery-time and commission endpoints (401/403/200/400/404/409), a coupon round trip, delivery times set by an admin showing for a customer. ApiRouteCoverageTests (2, no DB needed): every route must ask for a sign-in unless its prefix is in the deliberate OpenPrefixes list, so a new unprotected endpoint fails the build.
- Found and removed: the unused Visual Studio template GET /WeatherForecast (was open to anyone). 1112 backend tests pass. Throwaway DB qc_http_test on NCIT-08 (drop when done).

## P29 Delivery slots (built; migration APPLIED to the dev DB 2026-11-02; not committed)
- Customers choose "as soon as possible" or an hourly-style window at checkout. Admin default settings plus per-store overrides (hours, window length 30-180 min, orders per window, cut-off, days ahead 1-7, ASAP on/off). India time; windows stored as UTC on the order.
- Backend: DeliverySlotSettings, SlotBookings, Order.DeliverySlotStart/End (migration AddDeliverySlots); SlotRules (pure, shared by the list and checkout); the window is re-checked inside the order transaction and a place is taken with one atomic MERGE; place given back on customer cancel, staff reject and unpaid-hold expiry. API: GET/PUT/DELETE api/admin/delivery-slots[/default|/stores/{id}], GET api/stores/{id}/delivery-slots; checkout takes deliverySlotStart. Portal order list sorts ASAP first then by window. 1103 backend tests pass on a throwaway DB (qc_slot_test on NCIT-08, drop when done).
- Portal: Delivery times screen + window on each order (188 tests). Customer app: Delivery time section at checkout, window on success/order screens, Marathi labels (580 tests). Partner app: window on card and detail (22 tests).
- Applied: backup retail-mobile-app_pre_slots_20261102.bak (verified), AddDeliverySlots applied, both APIs rebuilt and restarted. Still to do: phone rebuild, then you walk section V of test-cases.md (scheduling is off until an administrator switches it on in Delivery times). Scheduled orders are visible to the store at once; an ETA countdown is not shown for them.

## P28 Coupons (built; migration APPLIED to the dev DB 2026-11-01; not committed)
- Admin-only coupon codes (Percent with cap, Flat, Free delivery; minimum order, date window, total and per-customer limits, first order only). The business pays: commission and store earnings are on the price before the coupon.
- Backend: Coupon and CouponRedemption tables, Order.CouponCode/CouponDiscount (migration AddCoupons); CouponRules (pure, shared); checkout applies it inside the order transaction with an atomic use counter; use is released on customer cancel, staff reject and unpaid-hold expiry; a store reducing an order recomputes the discount (percent follows, never grows) and the refund is the drop in what was paid. API: GET/POST/PUT api/admin/coupons, POST api/carts/{storeId}/coupon (preview). Reports: coupon cost card and CSV column. 1072 backend tests pass on a throwaway DB.
- Portal: Coupons screen (administrators). 179 portal tests.
- Customer app: coupon box in the cart, discount in cart/checkout/order bill, code sent with the order. 566 tests. Server messages are English only.
- Applied: backup retail-mobile-app_pre_coupons_20261101.bak (in the SQL Server Backup folder, verified), AddCoupons applied, both APIs rebuilt and restarted (5067 and 5000, health ready, coupon routes answer 401 without sign-in). Still to do: you walk section U of test-cases.md (no coupon exists yet; create one in the portal first). Phone app needs a rebuild for the coupon box, picture cache and accessibility fixes. Throwaway DBs on NCIT-08: qc_coupon_test, qc_throwaway_p27 (drop when done).

## 9.2 / 9.4 / 9.7 hardening (built, passing, not committed)
- 9.7: start-up warning when Media:RootPath is unset; "Several servers" checklist in RELEASE_AND_SECURITY.md.
- 9.4: product and offer pictures use cached_network_image (disk cache, decoded at display size). New package: the phone app needs a rebuild. flutter pub add also printed a Windows symlink message (Developer Mode); if the Android build complains, turn it on.
- 9.2: test/accessibility_test.dart (tap targets, labels, palette contrast). Fixed: See all / Voice search / EN-मराठी toggle now 48 dp; muted text colour lightened and the light gradient end darkened slightly for contrast.

## P27 portal tests (built, passing, not committed)
Admin portal now has a test runner: Vitest + jsdom through Angular's unit-test builder (`npm test` in admin-portal; dev packages vitest, jsdom). 170 tests: storage, config, auth service, guards, token-refresh interceptor, API service, and every screen except notifications, not-found and unauthorized (static pages). Writing them found and fixed five bugs: Stores page looped over the signal instead of its value; Products save messages were wiped at once; Placement bid message/error were wiped by the market reload; User master stayed on Loading after a failed load, save or status change. `src/test-setup.js` gives tests an in-memory localStorage (Node 25 breaks the built-in one). CI portal job runs `npm test` before the build. Screens are tested by calling their methods with a stand-in ApiService.

## P26 Google Maps address picker (committed 6e19949; map PAUSED)
Full-screen map with a fixed centre pin in the address editor (**Choose on map**), hidden when the build has no key. The key is read at build time from `mobile/android/local.properties` (`MAPS_API_KEY=`, git-ignored; GitHub secret in the release workflow); the app only asks Android whether a key exists, never reads it. No server change, no migration. On the phone the button shows but the map is blank: Google returns INVALID_ARGUMENT / authorization failure for package com.quickcart.quickcart_customer. Cause is the Google Cloud side (Maps SDK for Android not enabled in the key project, billing not linked, or key/restrictions wrong), not the app. PAUSED by the user; resume by fixing the key, then cases T1-T8. Cases: section T. Customer app 543 tests. Not done: store service-area circles, live delivery map, store/portal maps (the user chose only the address picker for now).

## Ideas not started
Push notifications (needs Firebase project), crash reporting (needs an account), tests for the remaining portal screens, live delivery map, store/portal maps.

## Waiting on the user
- Try the manual lists in `docs/test-cases.md` (sections A to K) and `docs/testing-notes.md`; send failed IDs.
- Google sign-in needs a Google Cloud web client id (testing notes A8). MSG91 account for real SMS. Razorpay methods enabled for the live payment test.
- Release steps are in `docs/RELEASE_AND_SECURITY.md`. Rotate the leaked SQL password (testing notes C).


## How we work (the user's rules)
- Short replies. Decisions one at a time with AskUserQuestion; recommended option first.
- Backend first with tests on a **throwaway** SQL database (`qc_pXX_test_<timestamp>`, created and dropped by Claude). **Stop before touching the dev database `retail-mobile-app`**: ask, back up (`.bak`, verified), `dotnet ef database update`, restart APIs, live-check with a throwaway customer, clean up.
- Commit only when asked; the user pushes. Never print secrets (they live in user-secrets).

## Run recipe (Windows, Git Bash)
- Scratch dir for builds: `ArtifactsPath=C:/Users/usern/AppData/Local/Temp/claude/C--Users-Omkar-Personal-retail-app-source-mobile/2c1b9f76-233d-4c85-8e20-6b03d7041646/scratchpad/art` (run) and `.../art_test` (tests).
- Env: `ASPNETCORE_ENVIRONMENT=Development ConnectionStrings__QuickCommerceDb="Server=NCIT-08;Database=retail-mobile-app;Integrated Security=true;TrustServerCertificate=true"`.
- Phone API 5067: `ASPNETCORE_URLS=http://localhost:5067 dotnet run --no-launch-profile -p:ArtifactsPath=$ART`. Portal API 5000: `dotnet $ART/bin/QuickCommerce.Api/debug/QuickCommerce.Api.dll`. Portal: `npm run dev` in `admin-portal` (4200). Servers die when the shell that started them ends: start them with `run_in_background`.
- Backend tests with SQL: set `QUICKCOMMERCE_TEST_CONNECTION_STRING="Server=NCIT-08;Database=<throwaway>;Integrated Security=true;TrustServerCertificate=true;MultipleActiveResultSets=true"`, then `dotnet test QuickCommerce.Tests -p:ArtifactsPath=.../art_test`. Last run: 852 passed.
- `sqlcmd` needs `-E -C` (and `-I` when a script touches filtered indexes).
- Phone: `adb` is at `C:/Users/usern/AppData/Local/Android/Sdk/platform-tools/adb.exe`; `adb reverse tcp:5067 tcp:5067`; `flutter run -d RZ8T10RAY8Z --dart-define=API_BASE_URL=http://localhost:5067` (customer app in `mobile`, partner app in `delivery_app`).
- Heredocs in the bash tool break on long scripts: write files with the Write tool and run node scripts from the scratchpad.
- Development sign-in codes are in the phone API log: line "DEVELOPMENT sign-in code for +91...".
- Customer app tests: 510 pass (`flutter test`), analyzer clean. Portal: `npx ng build --configuration development`.

- 11 Dec: Payment methods row removed from Profile (saved cards later, UAT_PLAN PM2). Appearance buttons 48 high. New `UatFlowHttpTests` (store cancel after accept, failed delivery, complaint). It found a 500 after a partner reported a failed delivery (the order left the partner list, so the answer had no store): `DeliveryChange` now carries the store. Not yet republished to the dev API. Uncommitted.

- 12 Dec: Festival animations and offers/announcements notifications are on for everyone, no switch (user decision). App: both Profile switches removed, `festivalAnimationProvider` is a constant true (an old saved off is ignored; the phone's reduce-motion still applies). Server: offers reach every active customer, `OffersEnabled` is ignored and the preferences route always answers on (kept for older builds). Portal text updated. Order and payment updates were already always sent. A person can still turn notifications off in the phone's own settings. Also: browse as guest removed (opens on the sign-in page; `USE_SEED_DATA` keeps guests for the offline demo).

- 1 Jan: customer notification texts (bell and push, English and Marathi) no longer carry the order number. No migration. Server tests 1484 passed with SQL (throwaway DB, dropped). Dev API restarted; ON4 passed 2 Jan.
