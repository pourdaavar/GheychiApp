# Gillet · ژیلت

This GPL-3.0 fork of [Gheychi](https://github.com/MahdiyarGHD/GheychiApp) installs as `com.rineex.gillet`. The Play variant uses `com.rineex.gillet.play`. Select Gillet as the default SMS app after installation. It has separate preferences and local data. Android shares the SMS provider with the default messaging app. No private app data is migrated. Upstream APK updates are disabled.

## Build with Docker

Run from the repository root. Building the Android target accepts the Android SDK licences. Allow several GB for SDK, NDK, workload, NuGet packages and model downloads.

```sh
docker build -f build/plus.Dockerfile --target tests .
docker build -f build/plus.Dockerfile --target apk --output type=local,dest=artifacts .
```

Use the signed arm64 APK for testing. A generated debug signing identity may change when Docker layers are rebuilt. Use a stable private signing key for distribution and updates. Keep signing keys outside the build context.

## Google

Enable Google Tasks API and Google Calendar API in one Google Cloud project. Configure the OAuth consent screen and add your account as a test user when in testing. Create an Android OAuth client for the package above and the SHA-1 of the certificate signing the installed APK. Obtain it with Android build-tools `apksigner verify --print-certs path-to-signed.apk`. Register each signing certificate separately. No client secret is embedded.

On an Android device with Google Play services, open Settings → Integrations → Google. Connect Tasks or Calendar. The app requests the Tasks scope for lists and tasks, and calendar.events plus calendar.calendarlist.readonly for events and writable calendar discovery. Disconnect to switch accounts. If revocation fails, remove access in Google Account settings.

Long-press an SMS and choose a task or event. Edit the title and notes, choose a destination, then save. Task dates have no time. Timed events use the device time zone. An all-day end date is inclusive in the form. If a save is unconfirmed, check the destination before retrying.

## OpenRouter

In Settings → Integrations → OpenRouter enter a personal key, test it, choose a model by ID or search, and save. Configure tone, language and instructions here. Keep secrets out of instructions. Model charges and provider data policies apply.

Smart replies default to on for saved contacts when OpenRouter is configured. Change the default in OpenRouter settings or override it for one conversation in ⋮. Only the latest message in an open chat can trigger generation, and only if incoming, eligible and visible. One request produces up to three alternatives and may cost money. Tap an alternative to send its full text immediately using the selected SIM, bypassing the normal delay. This leaves any text you typed untouched. Long-press to append it to the editor instead.

Personalization uses the last 25 loaded messages from the active conversation to select up to 10 recent turns and three earlier examples of your sent replies. New successful replies inform future suggestions. No separate training database is kept. Turn off learning in OpenRouter settings to use only the latest incoming SMS and writing preferences.

Connect Google Tasks first. Swipe a bubble in either direction until the release cue appears, then release to save to the default Google Tasks list without a confirmation. Drag back to cancel. Long-press for an editable task or event. Smart replies also enable suggested titles, dates and event details. Original SMS text stays in notes. If extraction fails the original SMS is used. Review possible verification codes using the manual editor.

## Device checks

Test both app languages and a narrow screen. Verify the original app can coexist, switch the default SMS role, send and receive on each SIM, schedule a send, check spam filtering, then test both Google destinations and OpenRouter. Check denied consent, offline saves, cancellation, key replacement/removal and disconnect. Verify restarting preserves preferences and does not send drafts.

### Integration regression checks

- With a configured model, open a contact and an unknown sender. Verify up to three alternatives on the latest incoming SMS only, none after sending, no suggestions for unknown numbers by default, no automatic SMS send, and no automatic uploads of detected codes. Test swipes both ways, short drags, vertical scroll, cancellation and duplicate swipes.
- Type rapidly in the model search, then close it within 250 ms. Confirm no delayed redraw after closing. Pause typing and verify only the last query renders up to 30 matches.
- Select a timed event spanning three dates, toggle all-day twice and verify both original times and dates. Save in all-day mode and verify the last displayed day is included.
- With a test account, start a task or event save, edit notes while authorization is pending and confirm only the initial content arrives. Repeat with an OTP in the initial notes and cancel the warning. Verify no request is sent.

## Versioning

Tag stable releases on main as `gillet-vMAJOR.MINOR.PATCH` and release candidates on develop as `gillet-vMAJOR.MINOR.PATCH-rc.1`. Increment PATCH for fixes, MINOR for compatible features and MAJOR for breaking changes. After the initial 1.0.0 release, use a new tag for each published version. The release workflow strips the prefix for Android versionName and reserves version codes above 1000 for releases. The public [APK link](https://github.com/pourdaavar/GheychiApp/releases/latest/download/Gillet.apk) follows the latest stable release.
