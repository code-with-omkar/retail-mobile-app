# Play Store submission, customer app (DRAFT)

Package: `com.quickcart.quickcart_customer`. Fill every [bracket]. The name is still to be confirmed by the client.

## Listing

**App name** (30 max): QuickCart: Local Grocery (**pending**, with the logo)

**Short description** (80 max): Order groceries from your neighbourhood shop and track it to your door.

**Full description:**

QuickCart brings your neighbourhood shop to your phone.

- Shop vegetables, fruits, dairy, groceries and snacks from stores that deliver to you
- See offers and apply coupons
- Pay online or by cash on delivery
- Follow your order from packing to your door
- Save addresses and favourite items, and order again quickly
- Use the app in English or Marathi

Availability depends on your delivery area.

**Category:** Shopping  
**Contact:** [support email], [phone], [website]  
**Privacy policy:** [published https address]

## Graphics needed
- Icon 512 x 512, feature graphic 1024 x 500
- At least 4 phone screenshots: Home, category, cart, order tracking

## Data safety answers

Check against the final build before submitting.

- Collects data: **Yes**. Encrypted in transit: **Yes** (with an https server). Users can ask for deletion: **Yes** (Profile, Delete account).

| Data type | Collected | Optional | Purpose |
|---|---|---|---|
| Name, email, phone | Yes | Phone is optional with email sign-up | Account, app functionality |
| Address | Yes | No (needed to deliver) | App functionality |
| Approximate and precise location | Yes | Yes | App functionality |
| User ID | Yes | No | Account |
| Purchase history | Yes | No | App functionality |
| Other user content (complaints, ratings) | Yes | Yes | App functionality |
| In-app search history and interactions | Yes, not linked to identity | No | Analytics |
| Crash logs and diagnostics | Only if Sentry is switched on | No | App stability |
| Device or other IDs (notification token) | Yes | Yes | Notifications |
| Payment card or bank details | No (entered with Razorpay) | | |

**Shared with third parties:** delivery details go to the store and delivery partner to fulfil the order. Confirm with whoever files the form how Google's definition of "sharing" applies to them and to service providers.

## Other declarations
- Ads: the app shows paid placements from stores, so answer **Yes, contains ads** (confirmed).
- Target audience: 18 and over (confirmed).
- Content rating: complete the questionnaire.
- Account deletion web address: Play also asks for a public page explaining how to delete an account: [address] (text in `legal/ACCOUNT_DELETION.md`).
- App access: give reviewers a test account and a delivery area that works. Do not write its password in this file.

## Before upload
- Release signing key, and its SHA-1 plus Play's signing SHA-1 added in Firebase
- Release build with `API_BASE_URL` (https), `GOOGLE_SERVER_CLIENT_ID`, `TERMS_URL`, `PRIVACY_URL`
- A new developer account may need a closed test before production: check the current Play Console rule early
