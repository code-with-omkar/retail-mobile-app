# Manual test cases

For the features built since the last round of testing. Tick the **Pass** column as you go; write what you saw in **Note** when something is off and send it to me.

## Setup

| What | How |
| --- | --- |
| APIs | Phone API `http://localhost:5067`, portal API `http://localhost:5000`. Ask Claude to restart them if they are down. |
| Portal | http://localhost:4200. Logins: `admin` (administrator), `storemanager` (store staff of Kharghar). Passwords are in user-secrets: `dotnet user-secrets list` in `src/QuickCommerce.Api` (keys `Authentication:Development...Password`). |
| Delivery partner | username `deliverypartner`, password in the same list (`...DeliveryPartnerPassword`). |
| Phone | USB connected and unlocked, `adb reverse tcp:5067 tcp:5067`, customer app launched with `--dart-define=API_BASE_URL=http://localhost:5067`. |
| **Text-message codes** | In development nothing is sent. The code is written to the phone API's log. Read the newest one with: `Select-String "DEVELOPMENT sign-in code" $env:TEMP\api.log \| Select-Object -Last 1` (PowerShell). The line ends with the 6-digit code. |
| Test data | Use made-up numbers like `9000011111`, `9000022222` and throwaway accounts. Do not use your own account for the deletion cases. |

---

## A. Phone code sign-in (customer app)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| A1 | Profile, Sign in / Register. | Welcome shows **Continue with phone**, then Log in and Create account. No Google button (it is not set up). | ☐ | |
| A2 | Continue with phone, type `12345`, Get OTP. | "Enter a 10-digit number". Nothing sent. | ☐ | |
| A3 | Type `5876543210` (starts with 5). | Same message: not a mobile number. | ☐ | |
| A4 | Type `9000011111`, Get OTP. | Code screen: "Enter the 6-digit code sent to +91 90•••••11", countdown "Resend code in 0:30". | ☐ | |
| A5 | Type a wrong code (for example 000000), Verify. | "That code is not valid or has expired…". Boxes cleared. Still signed out. | ☐ | |
| A6 | Type the right code from the log, Verify. | Signed in, back on Home. Profile shows the phone number and **Phone number verified**. | ☐ | |
| A7 | Profile, Log out. Sign in again with the same number (wait for the countdown, get a new code). | Same account (name and orders the same). Only one account exists for that number. | ☐ | |
| A8 | Ask for a code, then tap **Resend code** after the countdown, then use the **first** code. | The first code no longer works. The newest does. | ☐ | |
| A9 | Ask for a code and enter wrong codes five times, then the right one. | After five wrong tries even the right code is refused; ask for a new one. | ☐ | |
| A10 | Ask for a code, wait 5 minutes, use it. | Refused (expired). | ☐ | |
| A11 | Ask for codes for the same number six times in an hour (waiting 30 s between). | The sixth is refused: "Too many attempts…". | ☐ | |
| A12 | Use the same right code twice (go back and enter it again). | Second use is refused. | ☐ | |
| A13 | Switch to Marathi (Profile, Language) and open the phone and code screens. | Texts are in Marathi, nothing cut off. | ☐ | |

## B. Verify the phone of an email account (customer app)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| B1 | Create an email account with phone `9000022222` (Create account). Profile. | A **Verify phone number** row ("So you can sign in with a code"). | ☐ | |
| B2 | Tap it, Get OTP, enter the code from the log. | "Number verified…". Profile now shows **Phone number verified**. | ☐ | |
| B3 | Log out, then Continue with phone, `9000022222`, code. | You land in the **same** account (the email account's name/orders), not a new one. | ☐ | |
| B4 | Edit profile and change the phone to another number. | Profile shows **Verify phone number** again (a new number must be verified). | ☐ | |
| B5 | With a second account, try to verify `9000022222`. | "This number is already verified on another account." | ☐ | |
| B6 | Before verifying: a phone typed into an email account's profile but **not** verified; sign in with that number by code. | You get a **new** account, not the email one. | ☐ | |

## C. Google sign-in (only after the setup in testing notes A8)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| C1 | Welcome. | **Continue with Google** is shown. | ☐ | |
| C2 | Tap it, choose an account. | Signed in. Profile shows your Google name and email. | ☐ | |
| C3 | Close the account picker without choosing. | Nothing happens, no error. | ☐ | |
| C4 | Create an email account with the same address first, then use Google with that address. | You enter that account, and the old password stops working (use "Forgot password" to confirm). | ☐ | |

## D. Account deletion (throwaway account only)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| D1 | Create an account, add an address. Profile, Delete account. | Explanation, a password box and a "Type DELETE" box. | ☐ | |
| D2 | Press Delete my account with nothing filled in. | Both boxes complain. Nothing deleted. | ☐ | |
| D3 | Wrong password with DELETE. | "Your password is not correct." | ☐ | |
| D4 | Place a cash order, then try to delete. | "Finish or cancel your open orders first." Account stays. | ☐ | |
| D5 | Cancel the order (or let the store complete it), then delete with the right password and DELETE. | "Your account was deleted." You are signed out on Home. | ☐ | |
| D6 | Try to log in with the old email and password. | Refused. | ☐ | |
| D7 | Portal, Orders: find that account's old order. | The order is still listed; the customer shows as "Deleted customer", with no address. | ☐ | |
| D8 | Phone-code account: delete it. | No password box; DELETE alone works. | ☐ | |

## E. Catalogue, pictures and stock (portal, then phone)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| E1 | Portal as `admin`: Catalog. | List with thumbnails, search box, **New product**. | ☐ | |
| E2 | New product: SKU `TC-1`, name, category, unit `250 g`, price `40`, MRP `50`, Create. | Created; the editor opens with one size marked **default**. | ☐ | |
| E3 | Create another with the same SKU. | "That SKU is already used." | ☐ | |
| E4 | Price `0`, or MRP below price. | Refused with a clear message. | ☐ | |
| E5 | Edit details: change name and description, Save. Add a Marathi name, Save Marathi. | Saved. After you Remove Marathi it is gone. | ☐ | |
| E6 | Add a second size `500 g`, price `70`. Make it default. | Product price in the list becomes ₹70; the first size can now be switched off. | ☐ | |
| E7 | Try to switch off the default size. | Not allowed (box disabled / message). | ☐ | |
| E8 | Upload a JPEG/PNG photo. | Thumbnail shows. | ☐ | |
| E9 | Rename a text file to `x.jpg` and upload it. | Refused ("Use a JPEG, PNG or WebP picture"). | ☐ | |
| E10 | Upload a photo over 2 MB. | Refused ("2 MB or smaller"). | ☐ | |
| E11 | Replace the photo, then Remove picture. | Old picture replaced; after Remove the placeholder letter shows. | ☐ | |
| E12 | Portal as `storemanager`: Catalog. | List only, **no** Edit or New buttons. | ☐ | |
| E13 | Stock: tick **Sells here** for the new size, quantity 10, Save. | "…saved." | ☐ | |
| E14 | Phone: Kharghar store, find the product. | Shows with its photo, the price, and Marathi name when the language is Marathi. | ☐ | |
| E15 | Untick Sells here, Save. Refresh the phone list. | The product disappears from Kharghar's list. | ☐ | |
| E16 | `admin`, Stock: pick a store and change stock. | Works for any store; a store manager sees only their own store. | ☐ | |
| E17 | Switch the product off (On sale unticked). | Gone from the phone for every store. | ☐ | |

## F. Delivery partner

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| F1 | Customer app: place a cash order from Kharghar. Portal as `storemanager`: Accept, Start packing, Mark ready. | Status Ready. A **Delivery partner** picker and Give button appear. | ☐ | |
| F2 | Pick Demo Delivery Partner, Give. | Row shows "by Demo Delivery Partner". **Complete** is gone. | ☐ | |
| F3 | Partner app: sign in as `deliverypartner`. | The order is listed with address and "Collect ₹… cash". | ☐ | |
| F4 | Partner: open it, check Call customer, Navigate, items. | Phone dialler and maps open; items match the order. | ☐ | |
| F5 | Partner: **I picked it up**. | Status On the way. Customer app: order shows partner name, Call and a **4-digit code**. | ☐ | |
| F6 | Partner: wrong code, Delivered. | "That code is not right." Still On the way. | ☐ | |
| F7 | Partner: right code, but cash `1`. | Refused: cash must equal the amount. | ☐ | |
| F8 | Partner: right code, exact cash. | Delivered. Customer sees "delivered" and the code card disappears. | ☐ | |
| F9 | Five wrong codes in a row on another order. | Locked for 15 minutes with a clear message. | ☐ | |
| F10 | Online-paid order: partner app. | Shows "Paid online", no cash box; Delivered needs code only. | ☐ | |
| F11 | As `storemanager`, try to give a Ready order of another store, or choose a partner of another store. | Not possible (not in the list / refused). | ☐ | |

## G. Paid placement (portal)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| G1 | `storemanager`: Stores → Paid placement, pincode `410210`, Show weeks. | Four upcoming weeks, "No bid yet", least to bid ₹500. | ☐ | |
| G2 | Bid ₹400. | Refused (below the minimum). | ☐ | |
| G3 | Bid ₹500 and pay with Razorpay (needs methods enabled). | Bid shows **Leading**. | ☐ | |
| G4 | Bid again without paying, then Cancel. | Becomes Cancelled, no charge. | ☐ | |
| G5 | `admin`: bid higher for another store and pay. | First bid becomes **Outbid (refunded)**. | ☐ | |
| G6 | Phone with an address in that pincode in the leading week. | The leading store is first with a **Sponsored** tag, only if it delivers there. | ☐ | |
| G7 | `admin`: change the minimum bid in Rules. | New bids obey it. | ☐ | |

## H. Who can do what (spot checks)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| H1 | Partner app login with a customer or store-staff account. | "This account is not a delivery partner." | ☐ | |
| H2 | Customer app login with the `admin` or `storemanager` account. | "This account cannot be used in the customer app." | ☐ | |
| H3 | Portal sidebar as `storemanager`. | Catalog (read only), Stock, Orders, Offers, Stores (Placement is reached from it); no user or role admin. | ☐ | |
| H4 | Open http://localhost:5067/media/products/ in a browser. | Not found (no folder listing). | ☐ | |

## I. Reports and the order list (portal)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| I1 | `storemanager`: Reports. | Last 7 days for Kharghar: revenue, orders, average, lost, cash/online, new customers, refunds; a bar per day; busiest hours; top products; running-low list. | ☐ | |
| I2 | Choose Today, Last 30 days, then Choose dates with an end before the start. | Each reloads; the bad range shows a clear message. | ☐ | |
| I3 | Place and deliver a cash order, then Reports, Today. | Orders +1, revenue rises by its total only after it is Delivered. | ☐ | |
| I4 | Cancel an order. | Counted under Lost, not in revenue. | ☐ | |
| I5 | `admin`: Reports, All stores. | Same figures for every store, a By store table, Platform income. Pick one store: table and income disappear. | ☐ | |
| I6 | Download orders (CSV), open in Excel. | One row per order with India times and money; no customer names, phones or addresses. | ☐ | |
| I7 | Orders page as `storemanager`; place a new order on the phone and wait up to 15 seconds. | The order appears at the top by itself, highlighted with **NEW**. | ☐ | |
| I8 | Accept it, then place another new order. | The new one is above the accepted one; delivered/cancelled orders stay at the bottom. | ☐ | |

## J. Order again and saved items (customer app)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| J1 | Orders, open a finished order, **Reorder**. | The Cart opens with the same items and quantities from the same store. | ☐ | |
| J2 | Before J1, put 1 of the same item in the cart. | Quantity becomes the old one plus the reordered one (not replaced). | ☐ | |
| J3 | In the portal Stock page, set one item of that order to 0 and reduce another to 1; reorder. | Zero item is listed as not available, the other is added at 1 and the cart says it was reduced. | ☐ | |
| J4 | Cart has items from a **different** store; Reorder. | A question "Start a new cart?". Keep my cart changes nothing; Order again empties it and fills it from the order. | ☐ | |
| J5 | Tap Reorder twice quickly. | Items are added once. | ☐ | |
| J6 | Open a product, tap the heart. | Heart fills; "Saved items" shows the product. | ☐ | |
| J7 | Tap the heart again. | Heart empties; the product leaves Saved items. | ☐ | |
| J8 | Log out, open a product, tap the heart. | You are taken to sign in; after signing in you return to the product. Nothing saved while logged out. | ☐ | |
| J9 | Save three products one after another. | Saved items shows the newest first. | ☐ | |
| J10 | Switch off a saved product in the portal Catalog. | It disappears from Saved items for the customer; switch it on again and it returns. | ☐ | |
| J11 | Sign in on another phone/account. | Each customer has their own list. | ☐ | |
| J12 | Marathi language. | Saved items, the heart tooltips and the reorder question are in Marathi. | ☐ | |

## K. Ratings (customer app and portal)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| K1 | Open a **delivered** order in the customer app. | A card "How was <store>?" with five stars, a comment box and Send rating (disabled until a star is chosen). | ☐ | |
| K2 | Choose 4 stars, write a comment, Send. | "Thank you for your rating."; the card now says "Your rating" with the stars and comment. | ☐ | |
| K3 | An order brought by the delivery partner. | Also "How was the delivery?" with its own stars (optional). A collected order has no delivery stars. | ☐ | |
| K4 | Change rating, pick other stars, Send. | The rating is replaced (still only one). Cancel leaves it as it was. | ☐ | |
| K5 | Type a comment containing < or >. | Refused with a clear message; stars kept. | ☐ | |
| K6 | A comment in Marathi with an emoji. | Accepted and shown back as written. | ☐ | |
| K7 | An order that is not delivered yet (Pending, On the way) or was cancelled. | No rating card. | ☐ | |
| K8 | Portal as `storemanager`: Reports, scroll to Customer ratings. | Average, count, spread bars, partner averages, latest comments with order numbers; no customer names. | ☐ | |
| K9 | Portal as `admin`, All stores then one store. | Ratings follow the store chosen. | ☐ | |
| K10 | Delete a throwaway account that gave a rating (A: see section D). | The rating's stars still count in the portal; the comment is gone. | ☐ | |

## L. Offers, discounts, your stores (customer app and portal)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| L1 | Portal as `admin`: Offers, Offer fees. Set the app-open fee, e.g. 150. | Saved; staff see it in their form. | ☐ | |
| L2 | Portal: new offer, title, message, upload a JPEG picture, pick a product, 20% off, end tomorrow, Create. | Offer in the list with picture, "20% off <product>, until ...". | ☐ | |
| L3 | Customer app Home (store covered by the offer). | "Offers for you" banner with the picture and "20% off". | ☐ | |
| L4 | Find the product. | New price, old price struck through, saving shown; every size is cheaper. | ☐ | |
| L5 | Add it to the cart and check out. | Cart and order use the lower price; order detail keeps the old price as the MRP. | ☐ | |
| L6 | Tap the offer notification (bell). | The offer screen opens (picture, message, products, "Shop at ..."). | ☐ | |
| L7 | Tap the banner, then "Shop at <store>". | Same offer screen; the button goes to that store. | ☐ | |
| L8 | Portal: End discount now. Refresh the app. | Prices back to normal; banner gone. | ☐ | |
| L9 | Portal: new quiet offer (notification off) with a discount. | No notification arrives, the banner and prices still change. | ☐ | |
| L10 | Portal as store staff: tick "show as a pop-up when the app opens". | The price shown includes the extra app-open fee. | ☐ | |
| L11 | Pay it (when online payment is on), reopen the customer app. | The pop-up shows once; Close hides it; it does not come back until the app is restarted. | ☐ | |
| L12 | Two offers on one product (10% and 30%). | 30% applies, not 40%. | ☐ | |
| L13 | Sign in as a customer with past orders. | "Your stores" shows up to four stores you bought from, newest first; tap one that delivers to you to switch. | ☐ | |
| L14 | Open that store's Home. | "Bought before" shows what you ordered there; add one to the cart. | ☐ | |
| L15 | Cancel an order, look again. | A cancelled order does not count in "Your stores" or "Bought before". | ☐ | |

## M. Order note and out-of-stock choice

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| M1 | Customer app Checkout. | "If an item is out of stock" with Call me (chosen), Remove it, Replace it; and a "Note for the store" box (200 characters). | ☐ | |
| M2 | Choose Replace it, write "Ring the bell twice", Place order. | Order placed. Order detail shows "Your note" and "Replace it". | ☐ | |
| M3 | Portal as `storemanager`, Orders. | The order row shows the note and "If an item is out of stock: replace with a similar item". | ☐ | |
| M4 | Place an order with no note and nothing chosen. | Detail shows only "Call me"; the portal row has no note line. | ☐ | |
| M5 | Type a note with < or >. | Refused; the order is not placed. | ☐ | |
| M6 | Note in Marathi. | Accepted and shown back as written. | ☐ | |
| M7 | Switch the app to Marathi. | Checkout headings, choices and "Your note" are in Marathi. | ☐ | |

## N. Store prices and the discount ribbon

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| N1 | Portal as `storemanager`, Stock: set a Store price below the shared one, Save. | Saved; a "% below the shared price" note shows. | ☐ | |
| N2 | Customer app Home / product list at that store. | Lower price with the old price struck through; pink "X% OFF" ribbon on the card. | ☐ | |
| N3 | Another store's customer view. | Still the shared price, no ribbon. | ☐ | |
| N4 | Add it to the cart, check out. | Cart and order use the store price; order detail keeps the old price. | ☐ | |
| N5 | Change the store price while it is in a cart, then check out. | Customer is asked to review the new price, then can order. | ☐ | |
| N6 | Clear the store price. | Back to the shared price; ribbon gone. | ☐ | |
| N7 | Set a store price above the shared price. | Shown as the price, nothing struck through, no ribbon. | ☐ | |
| N8 | Store price with an offer % on the same product (admin offer). | The offer takes its percent off the store price; ribbon shows the total saving. | ☐ | |
| N9 | Enter 0 or 3 decimals. | Refused with a message. | ☐ | |

## O. Commission and earnings

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| O1 | Portal as `admin`: Stores → Default commission. Set default 10%, one store 5%. | Saved; the store shows 5, others "(default 10%)". | ☐ | |
| O2 | Enter 101, -1 or 3 decimals. | Refused. | ☐ | |
| O3 | Place an order at each store (₹200 of items), mark them Delivered in Orders. | Both orders deliver normally. | ☐ | |
| O4 | Reports, Earnings by shop. | Per shop: sales ₹200, commission ₹20 (10%) or ₹10 (5%), "store keeps" includes delivery and handling fees. | ☐ | |
| O5 | Change the percent, look at the same report. | Old orders keep their commission; only new orders use the new percent. | ☐ | |
| O6 | Cancel an order. | It is not in earnings. | ☐ | |
| O7 | Portal as `storemanager`: Reports. | Only their own shop's earnings; no Commission page in the menu. | ☐ | |
| O8 | A product with a store price or offer. | Commission is on the discounted amount the customer paid. | ☐ | |

## P. Notification rule

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| P1 | Place an order. | Bell: "Order placed". | ☐ | |
| P2 | Store accepts, packs, assigns a partner; partner picks up. | No new bell notifications; the order screen timeline moves on each step. | ☐ | |
| P3 | Partner completes delivery with the code. | Bell: "Order delivered". | ☐ | |
| P4 | Store declines or customer cancels an order. | Bell: declined / cancelled. | ☐ | |

## Q. Delivery tracking

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| Q1 | Store gives a Ready order to the partner; partner opens My deliveries and picks it up. | A note "Sharing your distance with the customer while you deliver." shows; the phone asks for location permission once. | ☐ | |
| Q2 | Customer opens that order. | Within about 20 seconds a green line "<Name> is X km away, about N min" shows with the delivery code card. | ☐ | |
| Q3 | Partner moves closer. | The distance and minutes fall on the next refresh. | ☐ | |
| Q4 | Partner turns location off or the phone goes offline for over 5 minutes. | The tracking line disappears; the code card stays. | ☐ | |
| Q5 | Partner delivers with the code. | Tracking line gone; the order shows Delivered. | ☐ | |
| Q6 | Another customer or another partner tries the order. | No access (not found). | ☐ | |

## R. Store changes an order

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| R1 | Place a cash order of 3 of one item; portal as storemanager: Accept it. | The order row shows **Change items**. | ☐ | |
| R2 | Change items: set 1 instead of 3, add a reason, Apply. | Done; new total shown; the row total drops. | ☐ | |
| R3 | Customer app: open the order. | "The store changed your order": the item 3 to 1, the reason; the total is lower; a bell notification arrived. | ☐ | |
| R4 | Try to increase a quantity or remove every item. | Refused with a clear message (remove all: decline or cancel instead). | ☐ | |
| R5 | Order already Ready or out for delivery. | No Change items button; the API refuses. | ☐ | |
| R6 | A paid online order: change it. | Customer sees "Refund of ₹X is on its way", then "done" after a minute or two. Needs Razorpay methods enabled. | ☐ | |
| R7 | Delivery partner delivers a changed cash order. | Cash to collect is the new total. | ☐ | |
| R8 | Reports, Earnings by shop. | Sales and commission use the new product total. | ☐ | |

## S. Replacement products

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| S1 | Place a cash order of two different items; storemanager accepts it; Change items, Replace on one line: search a product, choose a size, quantity, Offer. | "Waiting for the customer" with a time. | ☐ | |
| S2 | Customer app: bell, open the order. | Yellow card: store is out of X, instead N × Y at ₹, total goes up/down by ₹, time left. | ☐ | |
| S3 | Tap Accept. | Order shows the new item and new total; the delivery partner will collect the new total. | ☐ | |
| S4 | Repeat; tap Decline. | The item is removed; the order shows what changed. | ☐ | |
| S5 | Repeat; wait over 5 minutes (about 6 with the job). | The item is removed on its own; the card goes. | ☐ | |
| S6 | Offer a second replacement while one is open. | Refused: already waiting. | ☐ | |
| S7 | Offer a replacement that is out of stock or the same size. | Refused with a clear message. | ☐ | |
| S8 | Paid online order: offer a dearer item. | Refused (cannot be charged); a cheaper one works and the saving is refunded. Needs Razorpay methods enabled. | ☐ | |
| S9 | An order with one line only: decline. | Proposal closes; item stays (the store cancels the order instead). | ☐ | |

## T. Map picker (customer app)

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| T1 | Without a key in `android/local.properties`: Addresses, Add address. | No **Choose on map** button; typing an address, current location and coordinates still work. | ☐ | |
| T2 | With the key: Add address. | **Choose on map** is shown under the other buttons. | ☐ | |
| T3 | Tap it. | Full-screen map with a pin in the middle, the address of that spot below, **Confirm location**. | ☐ | |
| T4 | Move the map. | The address text updates after you stop moving. | ☐ | |
| T5 | Confirm. | Back in the editor: the point is set, "We deliver here" (or not) shows, and the address line is filled if it was empty. | ☐ | |
| T6 | Type an address first, then choose on map and confirm. | Your typed address is kept; only the point changes. | ☐ | |
| T7 | Back without confirming. | Nothing changes. | ☐ | |
| T8 | Marathi language. | Buttons and hints are in Marathi. | ☐ | |

## U. Coupons

Needs the coupon migration applied to the dev database first (ask me). Sign in to the portal as an administrator.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| U1 | Portal: **Coupons** in the menu (administrators only). | The screen opens; store staff do not see it. | ☐ | |
| U2 | Create WELCOME10: Percent, 10, cap ₹50, minimum ₹200. | It appears in the list as Active with 0 used. | ☐ | |
| U3 | Create the same code again (any case). | Refused: that code already exists. | ☐ | |
| U4 | App: cart worth ₹250, type welcome10 (lower case), Apply. | "WELCOME10 applied", a Coupon line with the discount (₹25), To pay and the Checkout button are lower by that. | ☐ | |
| U5 | Remove two items so the cart is under ₹200. | The code stops applying and says how much more to add. | ☐ | |
| U6 | Type a wrong code. | "That code is not valid." and nothing changes. | ☐ | |
| U7 | Add the items back, check out (cash). | The order bill shows the Coupon line; the total is lower; portal shows the use (Used 1, Cost ₹25). | ☐ | |
| U8 | Set Uses per customer to 1, try the same code again on a new order. | "You have already used that code." | ☐ | |
| U9 | Cancel the first order in the app (before the store accepts). | The use is given back: portal Used goes down; the customer can use the code again. | ☐ | |
| U10 | Create a Flat ₹50 and a Free delivery coupon; try both. | Flat never takes more than the item total; free delivery takes off exactly the delivery fee and says so if delivery is already free. | ☐ | |
| U11 | Create one with First order only; try it with a customer who has ordered. | Refused: only for a first order. | ☐ | |
| U12 | Switch a coupon off in the portal; try it in the app. | "No longer available". Orders that used it keep their discount. | ☐ | |
| U13 | Store: accept an order that used a percent coupon, then Change items and remove one. | The discount shrinks with the order; for an online order the refund is the drop in what was paid. | ☐ | |
| U14 | Portal Reports for the period. | A **Coupons** card with the total given; Earnings by shop do not change because of coupons. | ☐ | |
| U15 | Marathi language: cart coupon box. | Labels are in Marathi (server messages stay English). | ☐ | |

## V. Delivery times (scheduled delivery)

Needs the delivery-slots migration applied to the dev database first (ask me). Sign in to the portal as an administrator.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| V1 | Portal: Stores → **Default delivery times**. | Administrators see it; the default is off ("As soon as possible only"). | ☐ | |
| V2 | Edit the default: switch on, 9:00 to 21:00, 60-minute windows, 3 orders each, cut-off 60, 2 days; Save. | Saved; the list shows the new summary. | ☐ | |
| V3 | Enter a 50-minute window or closing before opening; Save. | Refused with a clear message. | ☐ | |
| V4 | App: cart, Checkout. | A **Delivery time** section: As soon as possible, Today / Tomorrow chips, and hourly windows (none earlier than the cut-off). | ☐ | |
| V5 | Choose tomorrow 9-10 am; the green card changes; place the order (cash). | Order placed; the success screen and order detail say "Delivery: Tomorrow, 9 am - 10 am" instead of a countdown. | ☐ | |
| V6 | Portal Orders. | The order shows "Deliver Tomorrow, 9 am - 10 am"; orders for now sort before scheduled ones, soonest window first. | ☐ | |
| V7 | Book the same window until 3 orders exist (use test customers), then try a 4th. | That window shows Full and cannot be chosen; the others still work. | ☐ | |
| V8 | Two phones tap Place order for the last place at the same time. | Exactly one gets it; the other is told the time is no longer available and can pick another. | ☐ | |
| V9 | Cancel a scheduled order before the store accepts. | The place is given back (the window shows free again). | ☐ | |
| V10 | Store rejects a scheduled order. | The place is given back. | ☐ | |
| V11 | Online order, never paid, wait for the hold to expire. | The place is given back. | ☐ | |
| V12 | Turn "also offer as soon as possible" off; open Checkout. | No ASAP choice; Place order is disabled until a window is chosen. | ☐ | |
| V13 | Give one store its own settings (**Set own**); **Use default** later. | That store follows its own hours and limit; Use default returns it to the default. | ☐ | |
| V14 | Partner app: order handed to a delivery partner. | The card and the detail show "Deliver Tomorrow, 9 am - 10 am". | ☐ | |
| V15 | Marathi language: checkout. | Section title, chips and messages are in Marathi. | ☐ | |

## W. Today screen (store staff and administrators)

No database change: only the API needs restarting. Sign in to the portal as store staff (their store) and as an administrator.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| W1 | Portal: **Today** in the menu. | Store staff and administrators see it; as store staff it opens on your store at once. | ☐ | |
| W2 | As an administrator, open Today. | "Choose a store to see its day." until you pick one; then the counts appear. | ☐ | |
| W3 | Place an order in the app (cash) and leave it. | New goes up by 1. After 5 minutes a yellow alert says it has been waiting; after 10 it turns red/urgent. | ☐ | |
| W4 | Accept it, pack it, mark it ready and do not hand it over. | After 20 minutes a ready-but-not-collected alert (urgent at 40) says whether a partner has it. | ☐ | |
| W5 | Set an item's stock to 0, another at or below its reorder level (Stock screen). | One alert "items are out of stock" and one "running low" with the item names and how many are left. | ☐ | |
| W6 | Turn on delivery times with capacity 2; book a window with 2 orders (or 80% of the capacity). | An alert names the window as nearly full or full. | ☐ | |
| W7 | Place a scheduled order. | It shows under **Coming up** with its window, soonest first; it leaves the list once delivered. | ☐ | |
| W8 | Deliver an order. | Delivered today and Sales today go up by its total. | ☐ | |
| W9 | Leave the screen open. | It refreshes by itself about every 30 seconds without a loading flash. | ☐ | |
| W10 | A customer account opens /today. | Not allowed; the API refuses it. | ☐ | |

## X. Customer behaviour (anonymous analytics)

Needs the analytics migration applied to the dev database first (ask me), the APIs restarted and the phone app rebuilt.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| X1 | App: open it, search "tomato", open a product, add it, open the cart, open checkout, place a cash order. | Nothing looks different and nothing is slower. | ☐ | |
| X2 | Portal: **Behaviour** (store staff and administrators). Choose Last 7 days. | The funnel shows those steps for today (at least 1 opener, 1 product view, 1 add, 1 checkout, 1 order) and "tomato" under Top searches. | ☐ | |
| X3 | App: apply a wrong code and a valid code in the cart. | Behaviour: Coupon refused and Coupon applied counts go up; "Why coupons were refused" shows the kind (for example Code not valid), never the code typed. | ☐ | |
| X4 | App: at checkout choose a delivery window, then As soon as possible. | Behaviour, Every step: Chose a delivery time goes up by 2. | ☐ | |
| X5 | Search for your own phone number and for an email address. | Neither appears in Top searches. | ☐ | |
| X6 | Turn off mobile data, do a few things, turn it on. | The app never complains; later steps are counted. | ☐ | |
| X7 | As an administrator pick one store, then All stores. As store staff look at the same screen. | Numbers change with the store; staff see only their own store. | ☐ | |
| X8 | Customer account tries /behaviour in the portal. | Not allowed; the API refuses. | ☐ | |
| X9 | Next day, check Behaviour for a period that includes yesterday. | Yesterday's counts are still there (rolled into daily totals). | ☐ | |

## Y. Offer card designs and festival card upload

Needs the AddOfferCardDesign migration applied to the dev database first (ask me), the APIs restarted and the phone app rebuilt. Sign in to the portal as an administrator (the design choice is not shown to store staff).

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| Y1 | Portal: **Offers**, New offer. | Under Stores there is a **Card design** choice: Plain and eight festivals (Diwali, Ganeshotsav, Navratri, Holi, Sankranti, Gudi Padwa, Eid, Christmas). | ☐ | |
| Y2 | Pick Diwali and type a title. | A live card preview appears: plum card, gold motif, countdown chip, English and Marathi name, your title as the line, a Shop button. | ☐ | |
| Y3 | Try each of the eight designs. | Each has its own colours and motif; text is easy to read. | ☐ | |
| Y4 | Upload a card picture (about 700 x 352, 2:1). | The preview shows your picture with only the chip and the button over it; the built-in artwork is gone. | ☐ | |
| Y5 | Create the offer (with a discount and an end date). | Offer list shows "Card design: Diwali". The chip says how many days are left. | ☐ | |
| Y6 | App: open Home at that store. | "Offers for you" shows the festival card (taller than a plain banner), plain offers still show as banners beside it. | ☐ | |
| Y7 | Tap the festival card. | The offer opens with the same card at the top, the message and products below. | ☐ | |
| Y8 | App: switch to Marathi. | Chip, button and the offer line are Marathi; both festival names stay; nothing is cut off. | ☐ | |
| Y9 | App: largest text size in phone settings. | The card never overflows; long text is shortened. | ☐ | |
| Y10 | Sign in as store staff and create an offer. | No Card design choice is shown; the offer is a plain banner. | ☐ | |
| Y11 | Create an offer with Plain selected. | It shows as the usual banner. | ☐ | |
| Y13 | Portal (administrator): on a running offer press **Change card**, pick Holi, Save. | "Card changed."; the list shows Card design: Holi; the app shows the Holi card. | ☐ | |
| Y14 | Change card again: choose Plain banner and untick keep picture. | The offer goes back to the plain banner without the picture. | ☐ | |
| Y15 | Sign in as store staff. | No Change card button. | ☐ | |
| Y16 | App: open Home while a festival-design offer runs. | A Marathi greeting chip (e.g. शुभ दीपावली) sits under the date banner; products of that offer carry a small tag (e.g. DIWALI DEAL) on their picture. | ☐ | |
| Y17 | After the offer ends. | Greeting chip and tags are gone. | ☐ | |
| Y18 | App: while a festival-design offer runs, look at Home. | The top of Home has a soft wash of the festival colour; the four category tiles take the festival colour with a thin border and readable text. | ☐ | |
| Y19 | After the offer ends, or with only plain offers. | Wash and tile colour are back to normal. | ☐ | |
| Y12 | After the end date passes. | The festival card goes away with its offer. | ☐ | |

## Z. Switching organization (platform administrator)

Needs a second organization in the database (ask me to add a test one). Sign in to the portal as the demo administrator (a platform administrator).

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| Z1 | Portal: look at the top of any screen. | An **Organization** choice lists the organizations; yours is marked "(yours)". With only one organization nothing shows. | ☐ | |
| Z2 | Pick the other organization. | The portal reloads; a yellow banner says "Read-only: you are looking at ..."; stores, orders and offers are the other organization's. | ☐ | |
| Z3 | While there, try to create an offer or change a product. | Refused with a message that it is read-only; nothing is saved. | ☐ | |
| Z4 | Pick your own organization again. | Banner goes; your data is back and changes work. | ☐ | |
| Z5 | Sign in as store staff or a customer-facing admin (not platform admin). | No Organization choice. | ☐ | |
| Z6 | Sign out while looking at the other organization, then sign in again. | You are back in your own organization (the choice is forgotten). | ☐ | |

## AA. Crash reporting, refund wording and partner checks

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| AA1 | Run the apps and the API as usual (no Sentry key). | Everything works; nothing is sent anywhere. | ☐ | |
| AA2 | Cancel a cash order (before the store accepts). | Order screen: "This order was cancelled." and under it "You were not charged for this order." | ☐ | |
| AA3 | Cancel a paid online order. | Under the banner: your amount refund is on its way, 5 to 7 working days; in Marathi the same in Marathi. | ☐ | |
| AA4 | Store declines an online order that was paid. | Banner "The store declined this order." with the refund line. | ☐ | |
| AA5 | Partner app: open an order that is out for delivery, type a 2-digit code and press Delivered. | Message "Enter the 4-digit code from the customer." and nothing is sent. | ☐ | |
| AA6 | Partner app: clear the cash box and press Delivered. | "Enter the cash you collected." | ☐ | |
| AA7 | Partner app: type less or more cash than due. | A red note under the box says it is less or more than the amount to collect. | ☐ | |
| AA8 | (Only once you have a Sentry account) set Sentry:Dsn for the API, window.__SENTRY_DSN__ for the portal and --dart-define=SENTRY_DSN for the apps, cause a test crash. | The crash shows in Sentry with no user, no phone number, no request details. | ☐ | |

## AB. Clean v4 look (customer app)

Compare each screen with the design file (Clean v4 FINAL). Rebuild the phone app first.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| AB1 | Open the app. | White page, ink text, yellow buttons, Bricolage headings and Plus Jakarta text; Marathi in Mukta. | ☐ | |
| AB2 | Home. | Location row, search (14 px corners), offers as slim tinted strips (festival cards and picture offers keep their own look), Popular near you with #1 #2 badges and a grey line, Forgot something, Shop by category tiles in soft tints. | ☐ | |
| AB3 | During a festival (Diwali dates). | Festival gradient hero holds the place, search, festival name and a yellow Shop now. | ☐ | |
| AB4 | Product tiles anywhere. | Picture tile with soft tint, small green "N% off" pill, yellow + on the corner, name on one line with the size under it, price below. | ☐ | |
| AB5 | Categories tab. | Shop bar, left rail of category icons (selected has a yellow mark), products three across with the category name and item count. | ☐ | |
| AB6 | Orders (signed in). | White cards with a thin line; shop and date; status as a coloured pill (blue, yellow, green, red). | ☐ | |
| AB7 | Open a live order. | Small line (stage, shop, items), big "Arriving in..." heading, four-step bar, then the timeline. | ☐ | |
| AB8 | Profile. | Header with a yellow Edit button, quick cards of equal height, grouped white lists (Account only when signed in), language and theme toggles readable. | ☐ | |
| AB9 | Bottom bar. | Dark capsule with a yellow active icon and a yellow cart pill with items and total. | ☐ | |
| AB10 | Product page. | Light green In stock pill, dark green You save, muted Marathi name. | ☐ | |

## AC. Ads, order cards, offer designs and the product-page cart

Needs the AddAds and WidenOfferCardDesign migrations applied to the dev database (ask me), the APIs restarted and the phone rebuilt. Portal: sign in as an administrator.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| AC1 | Portal: open **Ads**. | A form (place, title, store, order, dates, picture, tap target) and an empty list. | ☐ | |
| AC2 | Upload a wide picture (about 1080 x 360), choose Home: top banner, tap target a category, Create ad. | "Ad created." The ad shows in the list as Live with 0 views. | ☐ | |
| AC3 | App (any customer, or not signed in): open Home. | The picture appears under the delivery rows with a small "Ad" mark and the title; tapping it opens that category. | ☐ | |
| AC4 | Portal: reload the list. | Views and taps went up (a view counts once per app start). | ☐ | |
| AC5 | Make ads for Home: between rows, Categories, Search, Cart, Order, Product page. | Each shows in its own place: between Popular and Forgot something; above the products in a category; above search results; in the cart above the coupon; on Order placed and the order screen; under You might also like. | ☐ | |
| AC6 | An ad for one store only; switch the app to another store. | It shows only at that store. | ☐ | |
| AC7 | Switch an ad off, or set it to end in the past. | It disappears from the app; the list says Off or Ended. | ☐ | |
| AC8 | Try an ad with a web link (https) as target; tap it. | It opens in the browser. A link starting http:// or javascript: is refused when saving. | ☐ | |
| AC9 | Two ads at one place. | They can be swiped, with dots; the one in view is counted. | ☐ | |
| AC10 | Orders tab (signed in, delivered order). | A coloured band and tinted header by state (blue, yellow, green, red), the shop first, then the order number and date, the items and a bold total, and a rating row. | ☐ | |
| AC11 | A delivered order you rated. | "You rated" with stars (and the delivery stars); the shop's average (for example 4.6 with its count) on the left. | ☐ | |
| AC12 | A delivered order not rated yet. | A yellow "Rate this order" button; tapping opens the order, where the rating form is. | ☐ | |
| AC13 | Portal: Offers, New offer: pick Fresh picks, Weekend sale, Big saver, Combo deal, Free delivery or New in store. | A live preview with its own colours and artwork; the chip says SPECIAL OFFER. In the app the card looks the same; no Home greeting or product tags (those stay with festivals). | ☐ | |
| AC14 | Product page: add items from You might also like. | A dark bar above Add shows the items and the total ("2 items · ₹90 · View cart") and moves with each add; there is also a cart button with a count at the top. | ☐ | |

---

When you are done, tell me the IDs that failed with a short note each. I will fix them and add an automated test for every real bug.

## AD. Design pass 2 and sub-categories

Phone rebuilt. Sub-categories need no migration. Portal: sign in as an administrator.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| AD1 | App: open Home in dark mode (Profile, Appearance). | Near-black page, soft dark cards, white text, yellow buttons, no purple gradient. Light mode is unchanged. | ☐ | |
| AD2 | Home with a festival on. | A rounded page-coloured sheet rises over the bottom of the festival banner (no hard edge). | ☐ | |
| AD3 | Look at the bottom bar. | A slimmer pill with four icons and a smaller cart pill; every icon is easy to tap. | ☐ | |
| AD4 | Look at icons on Home, Categories, Orders, Profile, Cart, Checkout. | Thin rounded line icons everywhere (stars and hearts stay solid). | ☐ | |
| AD5 | Portal: open **Categories**. | The tree with product counts. | ☐ | |
| AD6 | Add "Milk" under Dairy; add "Curd" under Dairy. | "Category added."; both show indented under Dairy; Dairy says 2 sub-categories. | ☐ | |
| AD7 | Try a sub-category under Milk; try a second "milk" under Dairy; try making Dairy a child of Snacks. | Refused each time with a clear message (two levels only; name exists; Dairy has sub-categories). | ☐ | |
| AD8 | Move a product into Milk (Catalog, edit product, category Milk). App: Categories, Dairy. | Chips All, Curd, Milk above the products (only sub-categories the shop carries). All shows Dairy and Milk products; Milk shows only Milk's. | ☐ | |
| AD9 | A category with no sub-categories. | No chips. | ☐ | |
| AD10 | Switch the app to Marathi. | The first chip reads सर्व. | ☐ | |
| AD11 | Home category tiles. | Main categories only (no sub-categories). | ☐ | |
| AD12 | Switch Milk off in the portal. | It disappears from the chips and Home. | ☐ | |

## Festivals (30 November)

Set-up: administrator in the portal; a store manager and a store employee; the customer app on a phone. To see a festival before its date, set `Festivals:PreviewDate` and restart the API (offers and orders still use today).

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| FV1 | Portal: Festivals, New festival, pick the Christmas look, set dates, Save draft. | Listed as Draft; the phone preview shows the colours, drawing and greeting in English and Marathi. | ☐ | |
| FV2 | Publish it. | Listed as Published. | ☐ | |
| FV3 | Publish a second festival that shares a day. | Refused, naming the first one. | ☐ | |
| FV4 | Pick a text colour close to the background. | A hard-to-read warning; saving still works. | ☐ | |
| FV5 | Upload a banner picture (700 × 352). | It shows in the preview and, once published, on the phone instead of the drawing. | ☐ | |
| FV6 | Copy to next year. | A draft one year later opens for correcting the dates. | ☐ | |
| FV7 | Delete a draft; try a published one. | The draft goes; a published one offers no delete. | ☐ | |
| FV8 | Phone, on a festival day (or preview): reopen the app. | Festival header and greeting, falling effect for 30 seconds, category tiles in the colours. No new app build. | ☐ | |
| FV9 | Switch the app to Marathi. | Greeting and line in Marathi, correctly written. | ☐ | |
| FV10 | Profile: look for a Festival animations switch. | There is none; animations cannot be turned off in the app. | ☐ | |
| FV11 | Turn off the phone's connection and reopen the app. | The same festival still shows. | ☐ | |
| FV12 | Store manager: New offer, choose the festival, a discount and products. | The end fills with the festival's last day; the offer is created. | ☐ | |
| FV13 | Try dates before or after the festival. | Refused: "Dates must be inside ...". | ☐ | |
| FV14 | Sign in as a store employee; open New offer. | No festival picker. | ☐ | |
| FV15 | Phone: open the offer, add a product, place a cash order (during the offer). | Festival card and product tag; the discounted price is charged. | ☐ | |
| FV16 | Switch the festival off. | Home returns to normal on the next open; the offer keeps its discount with a plain card. | ☐ | |
| FV17 | After the festival's last day (preview a later date, and wait for the offer's end). | No festival on Home; the discount has ended. | ☐ | |

## Delivery partners and stores (30 November)

Set-up: administrator and store staff in the portal; two stores; one delivery partner; the delivery app on a phone.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| DP1 | Portal, Users: edit the delivery partner, tick a second store, save. | The list shows the primary store and "+1 more". | ☐ | |
| DP2 | Orders: mark one order Ready in each of the two stores; open the partner list of each. | The partner is offered for both. | ☐ | |
| DP3 | Give both orders; open the delivery app. | Both listed, each naming its own store to pick up from; both can be delivered. | ☐ | |
| DP4 | Users: untick the second store; try the partner for that store's orders. | Not offered any more; orders already given stay with the partner. | ☐ | |
| DP5 | Make an order Ready in a store with no partner. | "No delivery partner serves this store..." instead of an empty list; Complete still works. | ☐ | |

## Stock list pages (30 November)

Set-up: administrator and a store manager in the portal; a store carrying more than 20 product sizes.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| SK1 | Open Stock; move between pages; change the rows per page. | 20 rows at first, "Showing 1-20 of ..."; each page comes quickly. | ☐ | |
| SK2 | Search part of a product name; turn on "Only what we sell". | Results from all pages, starting at page 1; "Nothing matches." when there is none. | ☐ | |
| SK3 | Change a quantity, do not save, go to page 2 and back. | The typed value is still there, marked, with "1 change is not saved". Save clears the note. | ☐ | |
| SK4 | Change the store (administrator or manager of two stores). | The other store's figures from page 1; saving changes only that store. | ☐ | |

## Crash reporting (30 November)

Set-up: a Sentry account with a Flutter project; its key. Steps in `docs/CONFIGURATION.md` (Crash reporting).

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| CR1 | Build the customer app with the key and `SENTRY_TEST_EVENT=true`; open it. | Within a few minutes Sentry shows "QuickCart crash reporting test" with the chosen environment, and no user, phone number or address. | ☐ | |
| CR2 | The same for the delivery app. | As CR1. | ☐ | |
| CR3 | Build again without the test value; open both apps. | No new test error. | ☐ | |

## Push notifications (1 December)

Set-up: steps in `docs/PUSH_NOTIFICATIONS.md` done; both apps installed.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| PN1 | Sign in to each app on a phone. | It asks to allow notifications. | ☐ | |
| PN2 | Customer app in the background; the store accepts and then delivers an order. | Notifications for the steps that ring the bell; tapping opens the order. | ☐ | |
| PN3 | Customer app open; a notification arrives. | A bar at the bottom with View; the bell count rises. | ☐ | |
| PN4 | Switch the customer app to Marathi; repeat. | The message is in Marathi. | ☐ | |
| PN5 | Portal: give a Ready order to the partner, delivery app in the background. | "New delivery" with the order number; tapping shows it. | ☐ | |
| PN6 | Sign out of each app; repeat the actions. | Nothing arrives on that phone. | ☐ | |
| PN7 | Publish an offer. | Customers with offers switched on get it; others do not. | ☐ | |

## Welcome screen (1 December)

Set-up: administrator in the portal; the customer app. A festival shows only on its days (or with `Festivals:PreviewDate`). The welcome screen shows at every fresh start of the app (build with `--dart-define=WELCOME_EVERY_TIME=false` to check the once-a-day rule).

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| WS1 | Portal: tick "Show a welcome screen" on a published festival running today. Open the app, close it fully, open it again. | The first start may show nothing (the app is learning of it); the next shows the festival's colours, drawing or banner, greeting and falling effect for 3 seconds. | ☐ | |
| WS2 | Open the app again the same day (without the testing setting). | No welcome screen. | ☐ | |
| WS3 | Tap Skip at once. | Home, ready to use. | ☐ | |
| WS4 | No marked festival: make an administrator offer with a discount, ticked "Show on the welcome screen". Open the app twice. | The offer with its percent; "View offer" opens it. | ☐ | |
| WS5 | Marathi; then set the phone to reduce motion (Settings, Accessibility). | Marathi words; the screen stands still, nothing falls. | ☐ | |
| WS6 | Close the app and tap a notification. | The order opens with no welcome screen. | ☐ | |
| WS7 | Store manager: New offer. | No welcome screen tick. | ☐ | |
| WS8 | Cancel the offer; open the app twice. | Gone by the second start. | ☐ | |

## Animations (1 December)

Set-up: `docs/ANIMATIONS.md`; a tall and a 2:1 Lottie file.

| ID | Steps | Expected | Pass | Note |
| --- | --- | --- | --- | --- |
| LT1 | Portal, a festival: upload the 2:1 file as Home header animation. | It plays in the preview on a suggested colour; changing the colour repaints it. Save. | ☐ | |
| LT2 | The same festival: tick the welcome screen, upload the tall file, save. | As LT1 in a tall preview. | ☐ | |
| LT3 | Try a .gif renamed .json, a file over 500 KB, and one with expressions. | Each refused with its reason. | ☐ | |
| LT4 | Phone on a festival day: open the app twice. | Welcome animation whole, on its colour to the screen edges, words readable. Home top plays the header animation on its colour. | ☐ | |
| LT5 | Switch to another tab and back; wait 30 seconds. | It pauses away from Home and stops after 30 seconds. | ☐ | |
| LT6 | Phone set to reduce motion. | Picture or drawing on the festival's colours; nothing moves. | ☐ | |
| LT7 | An offer with a welcome animation (no marked festival). | It plays, then View offer opens the offer. | ☐ | |

| LT8 | Upload a GIF, an animated WebP, a PNG and an MP4 in turn (each under its limit) as the welcome animation of a festival. | Each plays in the portal preview on a colour taken from its corner; the phone shows it on that colour; the MP4 has no sound. | ☐ | |
| LT9 | Upload a .lottie file. | Accepted and plays like a .json. | ☐ | |
| LT10 | Upload a renamed .exe, a 3 MB GIF and a 6 MB MP4. | Each refused with its reason. | ☐ | |

| LT11 | Portal, Ads: add an animation or MP4 (3:1) to an ad, save. Switch the ad off and on. | It plays in the preview; switching it off and on keeps the animation. | ☐ | |
| LT12 | Phone: open Home where that ad shows. | The animation loops in the ad on its colour, "Ad" mark still there; a tap still opens its target. | ☐ | |
| LT13 | Portal, Offers: Change card on an offer, add a card animation (2:1), save. | Phone Home: the offer card plays it with the title over it; the offer page shows it without a second title. | ☐ | |
| LT14 | Phone set to reduce motion; reopen Home. | The ad and the offer show their ordinary picture or card, nothing moves. | ☐ | |

## SZ. Picture sizes, offer products, coupon animation, removing offers (3 Dec)

| # | Steps | Expected | Result | Notes |
|---|---|---|---|---|
| SZ1 | Portal, New offer: pick Square, upload a 1080 × 1080 picture, create. | Phone Home and the offer page show it square, not cropped. | ☐ | |
| SZ2 | Repeat with Wide, Banner and Tall. | The card takes each shape. | ☐ | |
| SZ3 | Portal, Ads: pick Square or Tall, upload, save. | The ad takes that shape on the phone; old ads stay 3:1. | ☐ | |
| SZ4 | Portal, Change card: change the size of an existing offer. | The phone follows after a refresh. | ☐ | |
| SZ5 | An offer with a discount on 5 products. | Home shows 3 products under the card on the offer's colour, with "See all products". | ☐ | |
| SZ6 | Tap "See all products". | A page in the offer's colour: card and details on top, all products below; adding to cart works. | ☐ | |
| SZ7 | Cart: apply a working coupon code. | An animation plays once. | ☐ | |
| SZ9 | Phone Home with two or more offers; wait, then hold a finger on the row. | It moves to the next offer every 4 seconds, returns to the first after the last, and waits while held. | ☐ | |
| SZ10 | A place with two or more ads; wait, then hold a finger on it. | It moves every 4 seconds, returns to the first, and waits while held. | ☐ | |
| SZ8 | Portal, Offers: Remove offer, confirm. | Gone from the portal list and the phone; its discount stops. | ☐ | |

## CP — Category pictures and header colour

Needs the migration `AddCategoryImage` applied and the API restarted.

| # | Step | Expected | Done | Notes |
|---|------|----------|------|-------|
| CP1 | Portal (admin), Categories: Edit a category, choose a picture, Save. | Picture shows beside the category's name. | ☐ | |
| CP2 | Phone: Home category tiles and the Categories tab rail (reopen the app). | The picture replaces the icon; others keep their icon. | ☐ | |
| CP3 | Portal: remove the picture, Save. | The icon is back. | ☐ | |
| CP4 | Phone Home with two or more offers of different designs, no festival today. | The top (location, greeting, search) takes the offer's colour and changes as the offers move; text stays readable. | ☐ | |
| CP5 | Phone Home while searching, or with no offers. | Plain header. | ☐ | |

## SC — Countdown, Top picks, corners

SC1–SC3 need the database changes applied and the API restarted.

| # | Step | Expected | Done | Notes |
|---|------|----------|------|-------|
| SC1 | Portal, Offers: new offer with a discount, an end time and "Show a sale countdown". | Phone Home shows a countdown bar; tapping it opens the offer, which counts down too. | ☐ | |
| SC2 | Portal, Ads: edit an ad, set an end time, tick the countdown. | A countdown bar sits under that ad. | ☐ | |
| SC3 | Set an end time a few minutes ahead and wait. | The bar disappears when the time is up; the time matches the portal's end time. | ☐ | |
| SC4 | Phone Home. | No "Your stores" row; the stores list is still there. | ☐ | |
| SC5 | Categories tab. | Opens on "Top picks" with popular products; other categories work as before. | ☐ | |
| SC6 | Look at offers and ads on Home and the offer page. | Corners are clearly rounded. | ☐ | |

## EH — Error pages, maintenance and updates

Settings are in `AppStatus` (see CONFIGURATION.md). Put them back after each case.

| # | Step | Expected | Done | Notes |
|---|------|----------|------|-------|
| EH1 | Phone: turn off internet (or remove adb reverse), pull a screen again. | "No internet connection" bar and heading with Retry; goes away when back. | ☐ | |
| EH2 | Set `AppStatus:Maintenance` true. Reopen the apps; use the portal. | Apps show "We will be back soon"; portal shows a bar. They come back by themselves or on Retry after it is false. | ☐ | |
| EH3 | Set `AppStatus:Customer:MinVersion` to `9.0.0` and a `StoreUrl`; reopen. | "Update required" page; Update now opens the link. | ☐ | |
| EH4 | Set only `LatestVersion` to `9.0.0`. | A card offers the update; Later dismisses it. | ☐ | |
| EH5 | Same as EH3/EH4 with `AppStatus:Delivery` on the delivery app. | Same behaviour. | ☐ | |
| EH6 | Stop the API; use the portal. | "Cannot reach the server" message and bar. | ☐ | |

## SF — Store setup and placement on store cards

| # | Step | Expected | Done | Notes |
|---|------|----------|------|-------|
| SF1 | Portal as `admin`: Stores → New store; press Next with nothing filled. | Says what is missing and stays on step 1. | ☐ | |
| SF2 | Fill steps 1 and 2, skip the rest, Save store. | Store added with default delivery times and commission. | ☐ | |
| SF3 | Edit it: own delivery times and own commission, Save; open again. | Both kept; switching back to default removes them. | ☐ | |
| SF4 | Add a store manager on the Team step and Save. | Temporary password shown once; that person signs in, must change it, sees only this store. | ☐ | |
| SF5 | Add a person with an email already used. | Store is saved; the message names the person who was not added. | ☐ | |
| SF6 | Step 2 checkboxes. | Normal size, label beside each. | ☐ | |
| SF7 | Look at store cards. | Each shows "Sponsored in …", "awaits payment" or "Not sponsored"; Placement opens that store's bids only, with Show all. | ☐ | |
| SF8 | Portal as `storemanager`: Stores. | Paid placement button and links work; no default buttons, New store or Edit; menu has no Placement, Delivery times or Commission. | ☐ | |

## CT — Single Catalogue screen and store-owned products

Needs the `AddStoreOwnedCatalogue` database update. The menu now has **Catalogue** in place of Catalog, Categories and Stock; where older cases name those, use Catalogue.

| # | Step | Expected | Done | Notes |
|---|------|----------|------|-------|
| CT0 | Catalogue opens; open a category, then a sub-category; press Back to categories. Open Default commission, Delivery times, Placement and Marathi text from their buttons. | Category cards first; each opened screen has a Back button to where you came from. | ☐ | |
| CT1 | `storemanager`: Catalogue → + Category, then another inside it, with a picture. | Both marked "store" and editable; shared categories have no pencil. | ☐ | |
| CT2 | + Product with photo, name, size, price, opening stock in that category. | Listed with its stock; marked "store". | ☐ | |
| CT3 | Change price and stock in a row, Save; reload. | Both kept; the app shows the new price for that store. | ☐ | |
| CT4 | Phone: shop at that store, then at another store. | The new category and product show only in the manager's store (also in search). | ☐ | |
| CT5 | `admin`: choose All stores. | Shared prices are editable; the store's product is listed, marked "store". | ☐ | |
| CT6 | Upload file → Download template, add a line with a mistake, upload. | Preview says what happens per line and the mistake; nothing saved yet. | ☐ | |
| CT7 | Save the file; then upload it again with only stock changed. | First adds categories, products and stock; second only updates stock. | ☐ | |
| CT8 | Store employee: Catalogue. | Can change stock and price; no + buttons or Edit. | ☐ | |
| CT9 | Another store's manager: Catalogue and Offers product search. | The first store's own categories and products are not there. | ☐ | |
| CT10 | Catalogue → a product with more than one size (e.g. Daily Rice). | One line with a size dropdown; changing size shows that size's price and stock; Save keeps it. | ☐ | |
| CT11 | Stores → maximise a store card. | Card opens in the middle with **← Back to list**, which returns to the list. | ☐ | |
| NA1 | Portal signed out; place an order; then sign in to the portal. | The new order banner (and chime, after a click) announces the waiting order. | ☐ | |
| RF1 | Portal → Marketing → Referral: switch on, friend ₹50, referrer ₹75, minimum ₹199, 30 days; Save. | "Saved"; Profile → Refer a friend in the app now shows "Give ₹50, get ₹75". | ☐ | |
| RF2 | Second customer: Profile → Refer a friend → enter the first customer's code. | A coupon code appears; the first customer's list is unchanged until that order is delivered. | ☐ | |
| RF3 | Second customer places and gets an order delivered with the coupon. | First customer now has a ₹75 coupon in Refer a friend; another customer typing it in the cart is told it is not valid. | ☐ | |
| OF1 | Home with two offers, only one with "show countdown". | The sale-end bar is under that offer only. | ☐ | |
| OF2 | An offer with products on Home. | Its picture runs edge to edge; only the part under it is coloured. The popup of an offer has the same shape as its picture. | ☐ | |
| CA1 | Categories tab: tap each category. | A row of big coloured boxes; the top of the screen takes the colour of the chosen one. | ☐ | |
| OR1 | Orders: use the state and time chips (and store chips if more than one). | The list narrows; "Clear filters" brings it back. | ☐ | |
| AD1 | Portal → Ads: new ad, pick Screen = Cart and Position = Bottom; Save. | The ad shows at the end of the cart in the app, not at the top. Switch it off: it disappears. | ☐ | |
| AD2 | Make ads for Home Top, Home Middle, Home Bottom, Profile Top. | Each shows at its own place. | ☐ | |
| PI1 | Add a product with no picture whose name matches a product that has one. | The app shows the same picture. A product in a category with a picture shows the category's. | ☐ | |
| PI2 | Upload the product's own picture. | The own picture replaces the borrowed one. | ☐ | |
| SG1 | App: Profile → Suggest an improvement; write an idea and send. | A thank-you shows and the box clears. | ☐ | |
| SG2 | Portal (admin): Insights → Suggestions. | The idea shows with the customer's name, phone and time. | ☐ | |
| HS1 | Portal: Marketing → Home layout; move Only for you up, switch it on, set a colour, 2 rows, large boxes; Save. | Saved. The customer app's Home (reopened) shows it in that place, in that colour, in 2 rows. | ☐ | |
| HS2 | Attach an offer to Special offer and switch it on. | The app shows the offer's products under "Special offer"; See offer opens the offer. | ☐ | |
| HS3 | Switch Buy again off. | It no longer shows on Home, in any store. | ☐ | |
| HS4 | Special offer on, no offer attached; switch store in the app. | Products of every running offer show, each labelled with the store that made it, in every store. | ☐ | |
| OB1 | Portal: Offers; set two offers to Half row with orders 1 and 2, and a third to Full row, order 3. | In the app's Home, the two half banners sit side by side and the full one is on the next row. | ☐ | |
| OB2 | Change the order numbers so the full banner is first. | The full banner moves to the top; the two half banners share the row below. | ☐ | |
| OB3 | Set only one offer to Half row. | It fills its row; the rest show in the order set. | ☐ | |
| DL1 | Portal: Users; open the delivery partner and fill **Mobile number** and a Gmail address; save. | Saved. | ☐ | |
| DL2 | Delivery app: Sign in with mobile OTP; enter the partner's number and the code. | Signed in and the orders list opens, with no change-password prompt. | ☐ | |
| DL3 | Same screen with a number no partner has. | A clear "not registered" message; nobody is signed in or created. | ☐ | |
| DL4 | Delivery app: Sign in with Google using the partner's Gmail (needs the Firebase SHA-1). | Signed in. A Google account with a different email is refused. | ☐ | |
| ON1 | Customer app: Orders, an order, payment and the order-placed screen. | Each shows the store name and date and time, never the order number. | ☐ | |
| ON2 | Delivery app: orders list and an order. | Each shows the store name and the time it was placed, not the order number. | ☐ | |
| ON3 | Give an order to the partner with the delivery app in the background. | The alert says a new order was given to you, with no order number. | ☐ | |
| ON4 | Customer app: place an order and let it be delivered; open the bell in English, then in Marathi. | The messages and phone alerts never show the order number; tapping one still opens the order. | ☑ | Passed 2 Jan on the phone: alerts for a new order, bell in English and Marathi (older messages), tap opens the order. |
| DS1 | Portal (admin): Settings → Delivery dispatch. It starts **off**. Turn on, set 5 km, 8 km, 45 s, 3; Save. | Saved. A store manager cannot open the page. | ☐ | |
| DS2 | Delivery app: switch **On duty** with location off. | "Turn on location to go on duty." and it stays off. | ☐ | |
| DS3 | Switch on with location on, two partners on duty at different distances from a store. Store marks an order Ready. | Only the nearest partner gets a "New delivery offer" (push, and a yellow card). It shows km to the store, km delivery, cash and a countdown. The customer's address is not shown. | ☐ | |
| DS4 | The nearest partner taps **Decline**, or lets the time run out. | The next nearest partner is offered it. Nobody is asked twice. | ☐ | |
| DS5 | Accept. | The order is in My deliveries with the address and the usual steps. The other partner's card disappears. | ☐ | |
| DS6 | A partner farther than the partner-to-store limit; an order farther than the store-to-customer limit. | No offer. The store gives the order by name as before. | ☐ | |
| DS7 | Store gives an order to a named partner while an offer is showing. | The offer is withdrawn; accepting it says it is no longer available. | ☐ | |
| DS8 | Switch dispatch off in the portal. | No new offers. Stores assign by name as before. | ☐ | |
| DS9 | Sign out while on duty. | The partner goes off duty first. | ☐ | |
