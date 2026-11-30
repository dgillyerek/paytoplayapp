# Android release builds (Google Play)

`.github/workflows/android-build.yml` builds **Kingdom Defense** (`com.brightmoatstudios.kingdomdefense`, Theme A flavor
`fantasy_kingdom_a`) as a signed Android App Bundle (`.aab`) for Google Play.

## What a build is

| | |
| --- | --- |
| Trigger | every push to `main`; or **Actions → Android build → Run workflow** with format `aab` on any branch |
| Flavor | `-flavor fantasy_kingdom_a` → `FlavorBuildSettings.TryApplyFlavor` (same as menu **Survival/Use Theme A Flavor**): product name, company `Brightmoat Studios LLC`, bundle id, scenes, icons |
| Scripting | IL2CPP, ARM64 only |
| Target API | 36 (Android 16), required by Google Play for new apps and updates since 2026-08-31. Min API 26 |
| Signing | the upload key from repo secrets `ANDROID_KEYSTORE_BASE64` / `ANDROID_KEYSTORE_PASS` / `ANDROID_KEYALIAS_NAME` / `ANDROID_KEYALIAS_PASS`. The build fails rather than fall back to Unity's debug key |
| versionCode | `ANDROID_VERSION_CODE_OFFSET` (repo variable, default 0) + the workflow run number, so it rises on every run |
| versionName | `ANDROID_VERSION_NAME_PREFIX` (repo variable, default `0.1`) + `.` + run number |
| Output | workflow artifact `kingdomdefense-<branch>-<sha>-<versionCode>-aab`, kept 30 days |

Nothing secret is committed: `*.keystore`, `*.jks` and `*.aab` are gitignored, ProjectSettings has
`androidUseCustomKeystore: 0` with an empty keystore path, and the build clears the keystore settings again when it
finishes. For a local command-line build the same values can come from environment variables `ANDROID_KEYSTORE_NAME`
(path to the keystore), `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`.

## Uploading to Play

1. Open the finished run, download the `…-aab` artifact and unzip it.
2. Play Console → Kingdom Defense → **Testing → Internal testing** (or Closed / Production) → **Create new release** →
   upload the `.aab`.
3. Play rejects a versionCode it has already seen. Every run gets a new one; if this workflow is ever renamed or
   recreated, set the repo variable `ANDROID_VERSION_CODE_OFFSET` above the last uploaded versionCode first.

## One-time setup (Derek)

**GitHub (Settings of `dgillyerek/paytoplayapp`)**

0. Put the workflow live: it is staged at `ci/github-workflows/android-build.yml` because the bot's GitHub login
   lacks the `workflow` permission. Copy it to `.github/workflows/android-build.yml` on GitHub, or approve the bot's
   `gh auth refresh -s workflow` code so it can push it (`ci/github-workflows/README.md`).
1. *Actions → General → Actions permissions*: allow all actions, or at least GitHub-authored actions plus
   `game-ci/unity-builder@*`, `jlumbroso/free-disk-space@*`.
2. *Actions → General → Workflow permissions*: **Read and write permissions** (the phone-APK path publishes GitHub
   prereleases; the `.aab` path only needs read).
3. *Secrets and variables → Actions → Secrets*:
   - `UNITY_EMAIL`, `UNITY_PASSWORD`: already set.
   - `UNITY_LICENSE` (Unity Personal: full text of `Unity_lic.ulf`) **or** `UNITY_SERIAL` (Unity Plus/Pro serial).
     **Missing: no build can run until one of these is added.** How to get the `.ulf`: `Docs/android-phone-builds.md`.
   - `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`: already set
     (the CI key made for phone builds on 2026-10-26). It becomes the Play **upload key** at the first upload. To use your
     own upload key instead, replace all four **before** the first Play upload: `base64 -w0 upload.keystore` for
     `ANDROID_KEYSTORE_BASE64`. Keep an offline backup of whichever keystore and passwords you use.
4. *Variables* (optional): `ANDROID_VERSION_CODE_OFFSET`, `ANDROID_VERSION_NAME_PREFIX` (e.g. `1.0` for launch).

**Google Play Console**

1. A Google Play developer account (one-time US$25).
2. **Create app**: name *Kingdom Defense*, default language, Game, Free, accept the declarations. The package name is
   set by the first upload and can never change: `com.brightmoatstudios.kingdomdefense`.
3. **Play App Signing**: keep the default (Google-generated app signing key). The CI keystore above is the upload key.
4. Store listing art. Present: hi-res icon 512×512 at `store-listing/fantasy_kingdom_a/play_store_icon_512.png`
   (Direction-5 store icon, Derek PASS 2026-09-15). Legal and support (paste into the listing and Data safety form):
   website https://brightmoatstudios.com/, privacy https://brightmoatstudios.com/privacy.html, terms
   https://brightmoatstudios.com/terms.html, account deletion https://brightmoatstudios.com/delete.html, support
   support@brightmoatstudios.com. **Missing**: feature graphic 1024×500, at least 2 phone screenshots (portrait
   1080×1920 works), short and full description, content rating questionnaire, Data safety form, target audience,
   ads declaration.
5. Before the first production release on a new personal developer account, Play requires a closed test with at least
   12 testers for 14 days.

## App icons

From the locked Direction-5 store icon (`design/survival-theme-a-fantasy/direction-5/05_store_icon_fantasy_kingdom.png`),
committed under `Assets/ThemePack/fantasy_kingdom_a/art/store/`:

- `flavor_icon.png` (1024): default icon and Android legacy slots;
- `flavor_icon_round.png` (1024, circle-cut): Android round slots;
- `flavor_icon_adaptive_background.png` / `flavor_icon_adaptive_foreground.png` (432): Android adaptive layers. The
  foreground is the full icon art scaled into the 66 dp safe zone with its sky gradient carried out to the bleed; the
  background is the same gradient. It is not a separate cut-out castle layer, so the launcher parallax moves the whole
  picture. A layered source (castle on transparency + sky) from Design would give a true adaptive icon.

iOS icon slots are still empty (iOS is not in scope yet).

## Audience (13+ soft launch)

Soft launch: Canada, the Philippines, Australia, New Zealand. The build default is **13+** (`audience_mode: teen_plus` in `child_safety.json`). Do not tick under-13 ages or enroll in Families for this launch. The Families flip checklist is in `Docs/kids-audience.md`. Under-13 players are blocked from the game and their data is deleted.

In the build:

- No ad SDKs and no advertising-ID SDKs (guarded by `AndroidCiWorkflowTests`). Unity Ads, Unity Analytics and Unity
  crash reporting are off in `UnityConnectSettings`.
- `Assets/Survival/Editor/AndroidFamiliesManifest.cs` adds
  `<uses-permission android:name="com.google.android.gms.permission.AD_ID" tools:node="remove"/>` to the generated
  launcher and unityLibrary manifests, so no later dependency can bring the permission back through manifest merging.
  The workflow dumps the built `.aab` manifest with bundletool and fails if `AD_ID` appears, the package is not
  `com.brightmoatstudios.kingdomdefense`, or targetSdkVersion is not 36.
- Any analytics or crash SDK added later (workstream 4) must be Families-self-certified, run without the advertising
  ID, and be declared in Data safety.

In Play Console (final approval):

1. **App content → Target audience and content**: 13 and over only (13–15, 16–17, 18+). Leave under-13 unticked so the
   app is not in the Families program.
2. **Privacy policy URL**: https://brightmoatstudios.com/privacy.html. Counsel still reviews it for the launch
   countries: PIPEDA (Canada), the Philippine Data Privacy Act, the Australian Privacy Act and the NZ Privacy Act 2020,
   including whether Australia (under 18) or Quebec (under 14) needs a consent step. Account deletion URL for Data safety:
   https://brightmoatstudios.com/delete.html. Support: support@brightmoatstudios.com.
3. **Data safety form**: no advertising ID, no ads. Declare the device-generated account id, guild display name, chat
   messages, cloud-save progress and purchase history. Do not declare analytics until a vendor is chosen
   (`Docs/analytics-vendors.md`). In the Unity Dashboard, turn off IAP "Developer Data" collection before the store build.
4. **Ads declaration**: "No, my app does not contain ads".
5. **Content rating (IARC questionnaire)** and **Advertising ID declaration**: the app does not use the advertising ID.
6. Real-money sheets hide the "SANDBOX · no real charge" line unless the build is actually the free sandbox.
