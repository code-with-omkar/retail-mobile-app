# Push notifications

Built 1 December 2026 with Firebase Cloud Messaging, the same service MolBhav uses. Everything is off until the steps below are done.

## What is sent

| To | When | Opens |
|---|---|---|
| Customer app | Every notification the customer gets in the app (order, payment, offer), in the app's language | The order, or the notifications list |
| Delivery app | An order is given to the partner (English or the language registered; the app registers English) | The delivery list refreshes |
| Portal | Nothing. It has its own sound and alert | |

What a message carries: the title and text (a long text opens out), the small QuickCart icon on the brand yellow, the "updates" channel (so it pops up), and for an offer the picture (shown large) and the offer it opens (a tap goes to the offer, an order message to the order). The picture is sent only when `Push:ImageBaseUrl` is set, because the phone must be able to open the link. Google drops a message not collected within `Push:MaxAgeMinutes`.

A notification older than `Push:MaxAgeMinutes` is not pushed (it stays in the app's list). A phone belongs to whoever signed in on it last; signing out stops messages to it.

## Set-up (owner)

1. In the [Firebase console](https://console.firebase.google.com) create a project for QuickCart (separate from MolBhav, so keys and ownership stay apart). Google Analytics is not needed.
2. Add two Android apps and download each `google-services.json`:
   - `com.quickcart.quickcart_customer` into `mobile/android/app/`
   - `com.quickcart.quickcart_delivery` into `delivery_app/android/app/`

   Firebase may offer one file listing both apps; the same file then goes into both folders.
3. Project settings, Service accounts, Generate new private key. This file is a **secret**: keep it outside the project folder.
4. Point the API at it (development):

       dotnet user-secrets set "Push:Mode" "Firebase" --project src/QuickCommerce.Api
       dotnet user-secrets set "Push:FirebaseKey:KeyFile" "<full path of the key file>" --project src/QuickCommerce.Api

   On a server use the environment variables `Push__Mode` and `Push__FirebaseKey__KeyFile`.
5. Apply the database update `AddPushNotifications`, restart the API, build and install both apps, sign in and allow notifications.

Both `google-services.json` and the key file are ignored by git.

## Without Firebase

The apps build and run as before. To see on a development machine what would be sent, set `Push:Mode` to `Log` (refused in Production). Phones register only when the app has Firebase, so Log mode shows messages only for phones registered earlier.
