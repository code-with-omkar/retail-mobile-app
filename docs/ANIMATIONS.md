# Animations (Lottie)

Built 1 and 2 December 2026: welcome screen, festival header, offer cards, offer pages and ads. Administrators only.

| Place | Where it is set | Design size | Plays |
|---|---|---|---|
| Welcome screen, festival | Portal, Festivals, tick the welcome screen | 1080 × 1920 (tall) | Once, 3 to 6 seconds |
| Welcome screen, offer | Portal, Offers, tick the welcome screen | 1080 × 1920 | Once, 3 to 6 seconds |
| Offer card (Home) and offer page | Portal, Offers, **Change card** | 1080 × 540 (2:1) | Loops; the title is written over it on Home |
| Ad, in every place | Portal, Ads | 1080 × 360 (3:1) | Loops; the ad picture stays as the fallback |
| Top of Home during a festival | Portal, Festivals | 1400 × 704 (about 2:1) | Loops for the festival's 30 seconds of motion, then stands still |

The app shows the whole animation without cropping and paints the rest of the space the chosen colour (suggested from the file, changeable). Words are written by the app in English or Marathi, in dark or white to suit the colour.

## Formats

| Format | Limit | Notes |
|---|---|---|
| Lottie `.json` | 500 KB, 10 seconds | Colour around it is suggested from the file |
| Lottie `.lottie` | 500 KB unpacked | Unpacked on upload into one `.json`, with its pictures inside |
| GIF, animated WebP | 2 MB | Colour taken from the top left corner |
| PNG, JPEG, WebP (still) | 2 MB | A still picture instead of an animation |
| MP4 video | 5 MB | Plays without sound; no transparency; the app keeps the file on the phone |

The server decides what a file is from its contents, not its name, and refuses anything else.

## Rules for the file

- A Lottie file: everything inside it, no linked pictures or fonts, no expressions, 10 seconds or less. The server refuses these.
- A transparent background works best. Keep logos inside the middle 80%; on the welcome screen leave the bottom quarter clear.
- Little or no text inside the animation, as it cannot change to Marathi.
- Check that the licence allows business use.

## When it does not play

Festival animations are on for everyone (there is no switch in Profile). If the phone itself is set to reduce motion, or or a file that cannot be read, the picture or drawing shows instead. The welcome screen plays only a file already on the phone, so a new animation appears from the next start after the app has fetched it.
