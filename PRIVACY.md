<p align="center">
  <img src="design/gillet-icon.svg" width="84" alt="Gillet">
</p>

<h1 align="center">Privacy Policy &amp; Data Safety</h1>

<p align="center">
  <b>Gillet</b> (<code>com.rineex.gillet</code> · Google Play: <code>com.rineex.gillet.play</code>) · Open-source Android SMS/MMS manager<br>
  Effective date: 2026-12-16 · License: GNU GPL-3.0
</p>

<p align="center">
  <a href="PRIVACY.fa.md">فارسی</a> ·
  <a href="README.en.md">README</a> ·
  <a href="https://github.com/MahdiyarGHD/sms-spam-dataset">Dataset &amp; model</a> ·
  <a href="https://github.com/pourdaavar/GheychiApp/issues">Issues</a>
</p>

---

> Spam filtering stays on device. Sharing text for reports, Google or OpenRouter is optional.

## 🔒 Local-Only Data & On-Device Processing

- **SMS & MMS messages:** Your SMS inbox, conversations, drafts, folders, pinned chats, scheduled sends, trash, and spam quarantine records are stored locally on your device (in Android's Telephony storage and the app's local SQLite database and preferences).
- **On-device spam filtering:** Spam classification runs locally on your phone using an embedded spam model (`SpamModelStore` / `LinearSpamClassifier`). Incoming and historical messages are **never** automatically uploaded or sent to any server for filtering.
- **Contacts:** Saved contacts are read locally on your device to display contact names and photos and to avoid treating messages from known contacts as spam. Contact names, numbers, and photos never leave your device.

## 🌐 Network Requests & Optional Data Sharing

Gillet does not run background telemetry or tracking. **The Google Play build makes no network connections at all:** it does not ask for the `INTERNET` permission, so Android blocks it from the network, and its spam model only changes when Google Play updates the app. Everything in this section applies only to the standalone GitHub APK build, which uses network access (`INTERNET` / `ACCESS_NETWORK_STATE`) only for:

### Google and OpenRouter

Google authorization stores the account name and granted feature flags locally. Choosing a destination fetches lists or calendars. Saving sends the reviewed form fields to Google. Swiping a bubble past the release cue sends its text and any suggested task details to your default Google Tasks list immediately. Disconnecting requests revocation and clears the local account selection. Delete saved entries directly in Google.

An Android Keystore key protects the OpenRouter API key in non-backup storage. Testing and model lookup contact OpenRouter. Smart replies default to on for saved contacts when OpenRouter is configured. If the newest message in the open chat is incoming, eligible and visible, Gillet automatically sends that message with instructions, tone and language, to OpenRouter and the selected model provider. Personalization is on by default. It adds up to ten recent messages, up to three earlier replies from the same chat, and relative timing. Detected codes, long numbers, unsent drafts and failed sends are excluded. Turn off learning in OpenRouter settings for latest-message-only suggestions. Tapping a suggestion sends it immediately via SMS. Long-press to edit. In that chat, task and event actions also send the selected SMS and its timestamp for suggested details. Change the contact default in OpenRouter settings. Per-chat settings in the conversation menu override this default. No contact metadata is attached. Text can still contain personal details. Provider retention policies apply. Remove the key in Settings. Removing it does not delete past requests at the provider.

### Optional User-Initiated Spam / Not-Spam Reports
- **When it happens:** Only when you explicitly choose to report a message as **Spam** or **Not spam** and confirm sending in the editable preview dialog.
- **What is sent:** Phone numbers and web links are stripped automatically before the preview is shown, and you can edit or delete any personal details (such as names, OTP codes, or addresses) before tapping send. Only the edited message text and its label (`spam` or `ham`) are sent over HTTPS to a Google Form connected to the open-source [sms-spam-dataset](https://github.com/MahdiyarGHD/sms-spam-dataset) project.
- **What is not sent:** Gillet does not attach your phone number, sender address, contacts, account info, or device advertising/hardware IDs to a report.

### Spam Detection Model Updates
- **When it happens:** Periodically (or when you tap to check in Settings) to check for newer public spam classification models.
- **What happens:** The app fetches the public `manifest-linear.json` and `spam.lin` model files over HTTPS from the public GitHub repository [MahdiyarGHD/sms-spam-dataset](https://github.com/MahdiyarGHD/sms-spam-dataset). No SMS contents, contacts, or user identifiers are uploaded.

### App Updates (Distribution-Specific)
APK self-updates are disabled by default.

## 📱 Permissions Used

| Permission | Purpose |
|---|---|
| `READ_SMS`, `RECEIVE_SMS`, `SEND_SMS`, `RECEIVE_MMS`, `RECEIVE_WAP_PUSH` | Core default SMS app functionality: reading, receiving, organizing, and sending messages. |
| `READ_CONTACTS` | Displaying contact names/photos and excluding saved contacts from spam filtering (local only). |
| `POST_NOTIFICATIONS` | Showing local message, delivery report, and daily spam summary notifications. |
| `SCHEDULE_EXACT_ALARM`, `RECEIVE_BOOT_COMPLETED` | Delivering scheduled messages and daily spam summary notifications on time and restoring alarms after reboot. |
| `INTERNET`, `ACCESS_NETWORK_STATE` | Standalone only for model updates, reports, Google and OpenRouter |

## 🛡️ Ads, Analytics & Third-Party Trackers

- Gillet contains **no advertisements**, **no analytics SDKs**, and **no crash-reporting or behavioral tracking SDKs**.
- Links you choose to tap inside SMS messages or Settings (such as Help & feedback, Privacy policy, or Open-source licenses) open in your device's browser.

## 🗑️ Data Retention & Control

- **On-device data:** You can clear saved search queries and all quarantined spam records anytime in **Settings → Privacy & storage**, delete individual messages or empty Trash, or uninstall the app to remove its local database and preferences.
- **Voluntary spam reports:** Because submitted reports do not include user or device identifiers, individual anonymous entries sent to the public dataset cannot be tied back to you or removed after submission.

## 📊 Google Play Data Safety Summary

| Data Safety Category | Collected? | Shared with Third Parties? | Details |
|---|---|---|---|
| **Messages (Other in-app messages)** | No | No | Read and filtered on-device only; the Google Play build has no network access and cannot send spam/ham reports. |
| **Contacts** | No | No | Read locally on-device only; never uploaded. |
| **Personal info / Financial / Location** | No | No | Not collected. |
| **Device or other IDs** | No | No | Not collected. |
| **App activity / Crash logs / Diagnostics** | No | No | Not collected. |

- **Data encryption in transit:** Not applicable to the Google Play build, which makes no network requests. The GitHub APK build uses HTTPS for all of its requests.

## 📬 Contact

If you have questions about this policy or want to report a privacy issue, please open an issue at [github.com/pourdaavar/GheychiApp/issues](https://github.com/pourdaavar/GheychiApp/issues).
