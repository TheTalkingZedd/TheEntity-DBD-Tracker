# The Entity — DBD Bloodpoints Tracker

A Windows application that reads the Dead by Daylight account Bloodpoints wallet through an OBS screenshot and tracks wallet increases as Bloodpoints earned during the current stream.

## Stream tracking behavior

- The first confirmed wallet reading establishes the starting balance; it is not counted as earnings.
- A wallet reading must match across three consecutive OCR captures before it is accepted.
- Every confirmed increase is added to the live stream total, whether it appears in the lobby, menu, or post-match screen.
- Spending Bloodpoints never subtracts from the stream total. A lower wallet reading becomes the new baseline, so later increases count from the lower balance.
- The stream total and last confirmed wallet balance are saved together and restored after the app is restarted.
- **CLEAR STREAM TOTAL** clears the current stream total and its history. If a wallet balance is already known, that balance becomes the new baseline immediately; otherwise the next confirmed scan establishes it.
- Manual add/remove adjustments remain available and are saved with the stream total.
- The latest 100 wallet-gain and manual-adjustment entries are retained locally.

The app does not read player names or escape/death status. It does not subtract wallet spending from the amount earned during the stream.

## Automated EXE build

GitHub Actions builds a self-contained Windows x64 application whenever code is pushed to the `main` branch, or when the workflow is manually started. The workflow updates the `latest` GitHub Release with `TheEntity-Windows-x64.zip`.

## Connections

Defaults:
- OBS host: `127.0.0.1`
- OBS WebSocket port: `4455`
- OBS scene reference: `Audio/Video`
- OBS capture source: `Avermedia`
- Streamer.bot host: `127.0.0.1`
- Streamer.bot WebSocket port: `8080`

Enable OBS WebSocket Server in OBS under **Tools → WebSocket Server Settings**. Enter the configured port and password in the app.

In Streamer.bot, configure its WebSocket server and retain the action named **The Entity - Match Result**. Its Twitch Send Message sub-action should use `%message%`.

## Local data and settings

The active stream total, wallet baseline, and latest 100 history entries are stored at `%LOCALAPPDATA%\TheEntity\stream-bloodpoints.json`. OBS, Streamer.bot, message templates, and the Discord webhook setting are saved separately in app settings; passwords and the webhook are protected using Windows DPAPI.

When auto monitoring stops, the app sends the final stream total to connected Twitch and configured Discord destinations.

## OCR and build notes

The OCR engine uses English Tesseract data bundled into the application by the GitHub Actions workflow. The app icon is a custom DBD-inspired tally-mark design, not an official game logo.
