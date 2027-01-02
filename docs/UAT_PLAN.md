# QuickCart: UAT plan for 4 to 5 testers

Version 2, 30 November 2026. Replaces the 11 December plan and adds the festival calendar and themes. Effort figures are estimates. Prices are from web searches on 30 November, mostly third-party pages; confirm them on the supplier's site before paying.

## Summary

| Item | Plan |
|---|---|
| Release to testers | **25 December** (build handed over on the evening of 24 December) |
| Feature freeze | 18 December |
| Development testing | 21 to 23 December |
| UAT | 28 December to 8 January |
| Scope | All coding items (M and S) **and** the festival calendar and themes |
| Effort | About **22 developer days**, including 2 days of server setup |
| Team needed | **Two developers.** One developer cannot finish by 25 December (see the schedule) |

Notes on the date:
- 11 to 25 December is a **two-week** extension, not one.
- 25 December is a public holiday. Confirm testers will start then; otherwise start UAT on 28 December.

## 1. Coding to be done

### M: must do before testers start

| # | Item | Why | Days |
|---|---|---|---|
| M1 | **Done:** first administrator on a new server, from settings | Nobody could sign in on a new server | 1 |
| M2 | **Done:** phone sign-in switchable by setting, using the MSG91 OTP widget (tested live on 30 November) | Testers sign in with their phone number or email | 1 |
| M3 | **Done:** the portal's server address is set on the server, without a new build | The portal must call the hosted API | 0.5 |
| M4 | **Done:** delivery app release signing and server address by build setting (owner still creates the signing key) | Testers need a signed app that reaches the server | 0.5 |
| M5 | **Done:** a setting decides whether the platform administrator acts on orders; buttons are hidden when it is off | `admin` was refused when accepting | 0.5 |
| M6 | **In progress:** sample accounts switch off by setting; data templates in `docs/uat-data` are ready. **Waiting for the client data** | Current data is demonstration data | 1 (+ client input) |
| M7 | Commit and push pending changes; get the automated build passing on GitHub | Recent portal changes, the complaint access fix and notes are uncommitted | 1 |
| M8 | **Owner:** make the code repository private and change the leaked database password | Noted as public with an old password exposed | 0.5 (not in developer total) |

M1 to M7: **5.5 days**, of which M1 to M5 (3.5 days) are done as of 30 November.

### F: festival calendar and themes (new, details in section 2)

| # | Item | Days |
|---|---|---|
| F1 | **Done:** festival calendar and themes on the server, access rules, current and upcoming lists, database update, tests | 2 |
| F2 | **Done:** administrator's Festivals screen with date selection, theme editor, preview, copy to next year | 2.5 |
| F3 | **Done:** Offers and discounts: store manager chooses a published festival theme; date checks | 1.5 |
| F4 | **Done:** Customer app: read festivals from the server and apply the theme; remove the built-in list | 2.5 |
| F5 | **Done** (live checks FV1 to FV17 in `docs/test-cases.md` to be ticked): Move existing designs into the new calendar; test cases; testing | 1.5 |

Total: **10 days**.

### S: should do (all included)

| # | Item | Days |
|---|---|---|
| S1 | **Done:** new-order sound and banner in the portal (switch in the header); order screens fit phones and tablets | 1.5 |
| S2 | **Done** (live checks DP1 to DP5 in `docs/test-cases.md` to be ticked): Delivery partners: clear message when a store has none; allow more than one store | 1 |
| S3 | **Done** (live checks SK1 to SK4 in `docs/test-cases.md` to be ticked): Pages for the Stock list | 0.5 |
| S4 | **Done**: Reports error when no dates are given | 0.5 |
| S5 | App icon, splash screen, version number | 0.5 (+ artwork) |
| S6 | **Code done**; needs the Sentry key (checks CR1 to CR3 in `docs/test-cases.md`): Crash reporting for both apps | 0.5 |

Total: **4.5 days**.

## 2. Festival calendar and themes

### What exists today

| Area | Today | Limit |
|---|---|---|
| Festival dates | A fixed list inside the customer app (Navratri and Dussehra, Diwali, Holi) | Changing a date needs a new app build |
| Christmas | A card design only; **no calendar entry** | Nothing festive shows on Home on 25 December |
| Diwali | End date was moved to 30 November to preview the look | Must be replaced by real dates |
| Card designs | 8 festival and 6 everyday designs, fixed in the code | New designs need development |
| Who can use designs | Administrator only | Store staff are refused |
| Store offers | Any store staff member with a store can create offers and discounts | No theme choice |
| Coupons | Administrator only; the platform pays | Stores cannot create them |

### What will be added

**A. Administrator: Festivals screen**

| Field | Rule |
|---|---|
| Name in English and Marathi | Required |
| Start date and end date | Date pickers; end not before start |
| Greeting and short line | Shown on Home |
| Colours | Start from a ready preset (the 8 existing designs) or pick colours; unreadable text is warned about |
| Artwork | One of the built-in motifs |
| Falling effect | Petals, sparkles, confetti or none |
| Banner picture | Optional, 700 x 352, up to 2 MB |
| Status | Draft, Published or Switched off |

- Preview on a phone frame before publishing.
- **Copy to next year**, then correct the dates (festivals that follow the moon move each year).
- Two published festivals cannot overlap, so Home shows one theme.
- A festival used by a running offer can be switched off, but not deleted.
- Calendar belongs to the organization.

**B. Store manager: offers and discounts**

1. Sees published festivals that are running or start within 30 days, with a preview.
2. Creates an offer for their store and chooses a festival theme (or the plain card).
3. Discount dates fill in from the festival and must stay inside it.
4. Cannot create or change festival themes.
5. Existing offer fees apply (currently ₹0).

**C. Customer app**

- Home banner, falling effect, category tiles, product tags and greeting follow today's published festival.
- Offers show the chosen theme card.
- The last calendar is kept for poor connections.
- Adding or changing a festival needs **no new app build**.
- Festival animations and offer notifications are on for everyone: there is no switch (decided 12 December). Only the phone's own reduce-motion setting quiets the motion.

### Done when

- [ ] Administrator publishes a Christmas festival (for example 20 to 31 December) and it shows on a phone without a new build.
- [ ] Store manager creates a discount with that theme; customers of that store see it.
- [ ] Dates outside the festival are refused with a clear message.
- [ ] A draft or switched-off festival is not shown or selectable.
- [ ] Store staff who are not managers cannot choose themes (if decision 5 confirms this).
- [ ] After the end date, Home returns to normal and the discount ends.
- [ ] Marathi names show correctly.

### Not included

- Custom animations or drawing new motifs from the portal (an uploaded banner picture covers special artwork).
- Store managers creating coupons. If required: about 3 more days, and a decision on who pays the discount.

## 3. What is important and what can be left out

| Area | In UAT? | Note |
|---|---|---|
| Email sign-in, addresses, catalogue, cart, cash checkout | **Yes** | Core |
| Store: accept, pack, ready, change items, cancel, reject | **Yes** | Core |
| Delivery: assign, pick up, code, delivered, failed delivery | **Yes** | Core |
| Stock, prices, offers, discounts, coupons | **Yes** | Core for stores |
| **Festival calendar and themes** | **Yes** | New |
| Complaints and refunds | **Yes** | Known limit: refunds do not change commission or store earnings |
| Users, stores, temporary passwords, reports | **Yes** | Administrator setup |
| Online payment (test mode) | Optional, second UAT week | Needs Razorpay methods enabled |
| Ads, paid placement, offer fees, delivery times, ratings | Optional | After the core passes |
| Phone code sign-in (MSG91 widget) | **Yes** | Working since 30 November; each code uses MSG91 balance |
| Google sign-in | Leave out | Needs outside accounts |
| WhatsApp order alerts | Later (section 6A) | To be configured in MSG91 |
| Text and push alerts | Text alerts left out; push optional | Push built on 1 December, off until a Firebase project is set up (`docs/PUSH_NOTIFICATIONS.md`) |
| Several organizations and registration | Leave out | Registration not built; products are shared |
| iPhone app | Leave out | Never built; delivery app has no iPhone project |
| Live map tracking, rejection penalty, partner reports | Leave out | Later |
| Public Play Store listing | Leave out | Not needed for 5 testers |

### Payment methods (added 11 December)

| # | Item | When |
|---|---|---|
| PM1 | **Done (11 December):** removed the "Payment methods" row in Profile, which only said "coming soon" | Before feature freeze (18 December) |
| PM2 | Saved cards and UPI through Razorpay: link each customer to a Razorpay customer record and enable saved cards on the account. The app and server never store card details | After the 25 December release |

## 4. Development testing

### Where we are

| Check | Last result |
|---|---|
| Portal automated tests | 336 passed (30 November) |
| Server tests | 1375 passed (30 November) |
| Customer app tests | 688 passed, 17 skipped (30 November) |
| Delivery app tests | 30 passed (same time); run again |
| Live on the phone | Order placed, accepted, ready, assigned and picked up; phone sign-in through MSG91 |
| Manual lists | `docs/test-cases.md` (sections A to AC, and Festivals FV1 to FV17) and `docs/testing-notes.md` (most items unticked) |
| Tried by automated HTTP tests (11 December) | Cancel after acceptance, failed delivery, complaint and decision, temporary passwords (`UatFlowHttpTests`, `StaffPasswordHttpTests`). Still to try by hand on the phone |

### During coding
Each item is finished only with its automated tests passing and a check on the test server.

### 21 to 23 December, on the UAT server

1. All automated tests pass.
2. End-to-end journeys:
   - Register, add address, order, accept, pack, assign, deliver with code.
   - Store rejects; store cancels after accepting; stock and coupon are returned.
   - Store removes an item and offers a replacement.
   - Delivery fails, then the order is assigned again.
   - Complaint raised, approved, cash marked paid.
   - New staff user: temporary password, forced change, forgot password by email.
   - **Festival: create, publish, store offer with the theme, customer order with the discount, festival ends.**
   - Offer and coupon seen and used in the app.
   - Each role sees only its own screens and stores.
3. Restore a database backup once.
4. Try both apps on at least two Android phones using mobile data.

### Release criteria

- No open **blocker** (cannot order, deliver or sign in; wrong money; data seen by the wrong person).
- No open **major** problem without a written workaround.
- Minor and design points listed as known issues.

### Tester roles

| Tester | Role | Uses |
|---|---|---|
| 1 | Administrator (including festivals) | Portal |
| 2 | Store manager | Portal |
| 3 | Delivery partner | Delivery app |
| 4 and 5 | Customers | Customer app |

Each problem report needs: tester, date and time, screen, steps, expected result, actual result, screenshot, severity.

## 5. Accounts and subscriptions

| Service | For | Needed for UAT? | Indicative cost | Order by |
|---|---|---|---|---|
| Server (section 7) | API, database, portal | **Yes** | Monthly | 2 December |
| Domain name | `api.` and `portal.` addresses | **Yes** | Yearly fee | 2 December |
| HTTPS certificate | Required for release apps | **Yes** | Free (Let's Encrypt) | With server |
| Email (SMTP) | Password reset; server needs it to start | **Yes** | Free or low tier likely enough | 2 December |
| Google Maps key | Map picker in the address screen | Recommended | India page lists free monthly allowances; billing account needed | 7 December |
| Sentry | Crash reports | Recommended | Free developer plan (one user) | 7 December |
| Firebase App Distribution | Sending test builds | Recommended (or share files) | No charge expected; confirm | 11 December |
| Razorpay test mode | Online payment | Optional | Confirm with Razorpay | 18 December |
| MSG91 (OTP widget) | Phone sign-in codes | **Yes** (account and widget set up) | Per message; keep balance topped up. Ask MSG91 whether production needs DLT (about ₹5,900 once) | Check by 7 December |
| WhatsApp Business through MSG91 | Order alerts (later) | Not for the UAT release | About ₹0.115 utility, ₹0.86 marketing per message plus tax | Start approvals early |
| Google Play developer | Store distribution | Not for UAT | About US$25 once | Before launch |
| Apple developer | iPhone | No | Yearly fee | Later |

- Open accounts in the **client's business name**.
- A new **personal** Play account must run a 12-tester, 14-day closed test before public release. Organization accounts are exempt.
- Keys and passwords go on the server or in secret storage, never in code, chat or screenshots.

## 6. Is a separate store app needed?

**Not for UAT.** The web portal covers accept, pack, assign, change items and cancel, limited to the staff member's stores. The order list refreshes every 15 seconds. S1 adds a sound alert and checks the screens on phone and tablet.

**Decide after UAT.** Build a small orders-only app if staff work mainly from phones, miss orders when the screen is off, or need scanning or printing. It would need push notifications and a separate estimate.

## 6A. WhatsApp alerts (later, through MSG91)

Not built, and not part of the 25 December release unless the client asks for it.

| Step | Who |
|---|---|
| Choose a business phone number not already used in WhatsApp | Client |
| Connect WhatsApp in MSG91 and complete Meta business verification | Owner |
| Write message templates (order placed, accepted, out for delivery, delivered, cancelled, refund) in English and Marathi, and get them approved | Owner, with developer input |
| Ask customers to opt in, and let them switch alerts off | Development |
| Send alerts from the server, with an on/off setting per message and a log of failures (settings recorded in `docs/CONFIGURATION.md`) | Development |

Estimate: about **3 to 4 development days** after the number and templates are approved. Approval time is outside our control.

## 7. Hosting for UAT

| Item | Requirement |
|---|---|
| System | Windows Server 2022 with IIS and the .NET 10 Hosting Bundle (scripts in `deploy/iis`) |
| Size | 2 to 4 virtual processors, **8 GB memory**, 80 to 100 GB SSD |
| Region | India (Mumbai) |
| Database | SQL Server Express on the same server (10 GB database limit); set a memory limit |
| Web | HTTPS only; portal as static files; no public database port |
| Pictures | Folder outside the application (`Media:RootPath`), included in backups |
| Backups | Daily database and pictures, copied off the server |
| Redis | Not needed |
| Cost guide | AWS lists an 8 GB, 2-processor Windows bundle (IPv6 only) at US$70 a month; expect more with a public IPv4 address. Compare Azure and Indian providers |

Settings needed: database connection, sign-in signing key, issuer and audience, email host and sender, allowed portal address, picture folder. Database updates are a separate reviewed step.

## 8. UAT release steps

1. **Freeze** features on 18 December; only fixes after that.
2. Set version `1.0.0` with a new build number; tag the code `uat-1.0.0`.
3. Run all tests (section 4).
4. Back up the UAT database; apply database updates; load UAT data; publish the Christmas festival.
5. Deploy the API, then the portal.
6. Build signed customer and delivery apps for the HTTPS address.
7. Run the end-to-end journeys on the server.
8. On 24 December send testers: install link, sign-in details (privately), role guide, test list, report form, known issues.
9. **During UAT:** daily review; fix releases twice a week with a higher build number.
10. **Rollback:** keep the previous application folder, app files and database backup.

## Schedule (two developers)

**Developer A:** server code and portal. **Developer B:** apps, server setup and the S items.

| Week | Developer A | Developer B | Checkpoint |
|---|---|---|---|
| 30 Nov to 4 Dec | M1, M2, M3, M5, F1 | M4, server setup, S5, S6 | 4 Dec: festival API ready; server reachable |
| 7 to 11 Dec | F2, F3 | F4, S1 | 11 Dec: first test deployment |
| 14 to 18 Dec | M6, M7, fixes | F5, S2, S3, S4 | **18 Dec: feature freeze** |
| 21 to 23 Dec | Development testing and fixes | Development testing and fixes | 23 Dec: release decision |
| 24 to 25 Dec | Release | Release | Testers receive the build |
| 28 Dec to 8 Jan | UAT fixes | UAT fixes | 8 Jan: sign-off |

Each developer has about 11 days of planned work in 15 coding days. The rest covers fixes and slips.

### With one developer

About 22 days of work does not fit in the 15 coding days. Choose one:

| Option | Release | What changes |
|---|---|---|
| Keep all points | About **8 January** | Nothing dropped |
| Keep 25 December | 25 December | Drop all S items and move the festival feature (F1 to F5) to a fix release during UAT. The release has only the built-in festival list, with Christmas added to it |

### Risks

| Risk | Effect | Action |
|---|---|---|
| Server or accounts late | Testing slips | Order by 2 December |
| Client data late | Testing with demo data | Needed by 11 December |
| MSG91 balance runs out, or the server address is not allowed on the auth key | Nobody can sign in by phone | Check balance daily in UAT; add the UAT server address; email sign-in still works |
| Year-end holidays | Slow fixes during UAT | Agree who is available |

## Decisions needed by 1 December

1. Is a second developer available?
2. Release on 25 December, or hand over on 24 and start testing on 28?
3. Android only and cash only? (Phone and email sign-in are both on.)
4. May the platform administrator act on orders?
5. Festival offers: store managers only, or all store staff?
6. Do store managers need coupons, or offer discounts only?
7. Do store festival offers need administrator approval? (Assumed: no.)
8. Which festivals, dates and Marathi greetings should be loaded first?
9. Who pays for and owns the server and accounts, and who supplies store data?
10. Testers' names, roles and phone models.

## Sources

- [Google Maps India pricing](https://mapsplatform.google.com/intl/en_in/pricing/)
- [WhatsApp Business Platform pricing](https://developers.facebook.com/docs/whatsapp/pricing) and [India summary](https://myoperator.com/blog/whatsapp-business-api-pricing-india-2026)
- [MSG91 rates summary](https://echai.ventures/d2c/r/msg91-sms-pricing--t5-d2c-r063) and [DLT guide](https://productgrowth.in/insights/consumer/sms-dlt-registration-india/)
- [Google Play testing requirement](https://support.google.com/googleplay/android-developer/answer/14151465)
- [Amazon Lightsail bundles](https://docs.aws.amazon.com/lightsail/latest/userguide/amazon-lightsail-bundles.html)
- [Sentry pricing](https://sentry.io/pricing/)
