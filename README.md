# The Entity — DBD Bloodpoints Tracker

A Windows application that reads only the **MATCH** Bloodpoints value on Dead by Daylight's post-match **Bloodpoints Earned** screen.

## What it tracks

- Finds the lower-left **MATCH** label on the Bloodpoints Earned screen.
- Reads the number directly beneath that label.
- Adds that displayed match score to the stream Bloodpoints total.
- Announces the match score and updated stream total through the existing Streamer.bot action: `The Entity - Match Result`.
- Saves match history and the running total locally, including the date/time and total after each match.
- Requires two consecutive captures with the same score before recording.
- Ignores a repeated score while the same results screen is still active; a changed score can trigger the next match without restarting auto monitoring.
- Includes a custom Dead by Daylight-inspired tally-mark app icon (not an official game logo).

It deliberately ignores player names, escape/death status, category scores, the large **TOTAL** value, and **POST-GAME BONUS**.

## Automated EXE build

GitHub Actions builds a self-contained Windows x64 executable whenever code is pushed to the main branch, or when the workflow is manually started.

Open the repository's Actions tab, select **Build The Entity**, and download the **TheEntity-Windows-x64** artifact from a successful run.

## Connections

Defaults:
- OBS host: `127.0.0.1`
- OBS WebSocket port: `4455`
- OBS scene reference: `Audio/Video`
- OBS capture source: `Avermedia`
- Streamer.bot host: `127.0.0.1`
- Streamer.bot WebSocket port: `8080`

Enable OBS WebSocket Server in OBS under **Tools → WebSocket Server Settings**. Enter the configured port and password in the app.

In Streamer.bot, configure the WebSocket server and retain the action named **The Entity - Match Result**. Its Twitch Send Message sub-action should use `%message%`.

## Bloodpoints total

The stream total and the latest 100 matches are saved under the current Windows user's Local Application Data folder at `TheEntity/stream-bloodpoints.json`. Use **RESET STREAM TOTAL** to clear both the total and match history.

## Important

The number added is exactly the value displayed under **MATCH** on the Bloodpoints Earned screen. It does not try to reconstruct category scores, post-game bonuses, multipliers, or the account-wide total.
