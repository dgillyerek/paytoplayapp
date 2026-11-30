# Launch readiness handoff

Audit of `main` at `518f14bb` (Merge PR #239), done 2026-11-29. Soft launch target: Android / Google Play, 13+
(`teen_plus`), countries CA, PH, AU, NZ.

**Bottom line:** no feature is half-built. What remains is mostly Derek's account and console setup (Play Console,
CI secrets, prices, store listing) plus repo cleanup. Ordered by urgency.

---

## 1. Repo hygiene (do first)

- [ ] **About 140 uncommitted files on `main`.** It looks like a dead-code cleanup:
  - Deletes `BaseSystem`, `EventSystem`, `HeroSystem`, `MetaSystem`, `ResearchSystem`, `PortraitStage`,
    `SirAldricStrikePath`, and the `sir_aldric_*_census.json` / `*_mesh_vs_capture*.json` debug files.
  - Moves `RunnerBalance.cs` and `VesperaNoCape.cs` into `tests/Survival.Domain.Tests/`.
  - Removes the `com.unity.microsoft.gdk*` packages and `Assets/Resources/GDKEditionAutoGen`.
  - `.gitattributes`: the LFS rule becomes `*.blend`. `.gitignore` gains `.claude/`.
  - Adds `Backend/schema/009_indexes.sql`, which is untracked.

  Move it onto a branch and open a PR, or discard it.
- [ ] **10 old stashes** (`git stash list`), mostly Unity reimport dirt from 11–20 Nov. Check `stash@{0}`
  (`pre-pr-pull-20261120`) and `stash@{1}` (`laptop-local-edits-backup-20261117`) before dropping them.
- [ ] **Domain tests are red on the Windows checkout.** `dotnet test tests/Survival.Domain.Tests`: 31 failures, then
  "Test host process crashed". Backend `npm test`: 84 passed, 2 skipped, 0 failed.
  - **Line-ending artifacts.** Many tests assert text ending in `"\n"`, but with `core.autocrlf=true` files check out
    as `\r\n`. Affected: `ThemeAProjectSettingsTests` ×3, the `OtaTests` pace-check group, and
    `RemoteBalancePaceTests`. Their file content matches `HEAD`; only the line endings differ. Fix: a `.gitattributes`
    `eol=lf` rule for text files, or make the tests normalize line endings.
  - **Not yet triaged. These may be real, or may come from the uncommitted changes:**
    - `RunnerBalanceTests` ×4 (for example `free L27 ratio 1.10 < 1.15`)
    - `RunnerTests`, `RunnerEveryoneAttacksTests`, `RunnerCapMeleeBossTests`, `RunnerBossQuakeTests`
      (expected `Won`), and `RunnerWalkOnSpawnTests` (`L10: saw 150 of 277`)
    - The `*_attack_fbx_props_and_design_sot_match_design_md5` checks: Nightfang, Ashwyrm, Emberfang, Stormcrest,
      Vespera, Lyra
    - `VesperaNoCapeTests`, `SirAldric3DMotionTests`, `SirAldricExtraAttackTests`, `RunnerPickupPopupTests`
    - `ThemeARosterTests` ("Ashwyrm actor kept")
    - The host crash itself
  - Get a clean green run on CI or a Linux checkout before you call the build green.

## 2. CI / builds can't run yet

- [ ] **Add the `UNITY_LICENSE` (Personal `.ulf`) or `UNITY_SERIAL` (Plus/Pro) GitHub secret.** It's missing, so no
  Android or OTA build can run. How to get the `.ulf`: `Docs/android-phone-builds.md`.
- [ ] **Switch on the workflows.** `.github/workflows/` does not exist on GitHub. Copy `ci/github-workflows/android-build.yml`
  and `ota-content.yml` into it, or grant the `workflow` scope (`ci/github-workflows/README.md`).
- [ ] **Check OTA in the Unity Editor** (`Docs/OTA.md` § Not verified yet). It was written without the Editor:
  - Build content.
  - Check the splash progress bar, the offline fallback and the min-version block.
  - Build an `.aab` and confirm the in-app-update Gradle hook is added and the AD_ID check still passes.

## 3. In-app purchases (`Docs/IAP.md`)

- [ ] **Final prices.** `Assets/ThemePack/fantasy_kingdom_a/store/products.json` is marked `PLACEHOLDER PRICES`.
  Set them per product for CA, PH, AU and NZ.
- [ ] **Create the Play Console in-app products** with the exact IDs `com.brightmoatstudios.kingdomdefense.` +
  `hard_s`, `hard_m`, `starter_pack`, `merchant_bundle`, `temp_builder`, `power_t1`…`power_t6`, `track_premium`,
  `track_royal`, `track_royal_upgrade`, `pass_season`.
- [ ] **GCP service account.** Link it in Play Console (View financial data, Manage orders), enable the Android Developer
  API, and set `GOOGLE_PLAY_SERVICE_ACCOUNT_JSON` on the function.
- [ ] **Real-time developer notifications (RTDN).** Create the Pub/Sub topic, grant the Play publisher role, and add a push
  subscription to `/v1/iap/rtdn?token=<IAP_RTDN_PUSH_TOKEN>`.
- [ ] **Backend deploy.** Apply migrations `004`–`009` (including the new `009_indexes.sql`) to the Neon main database,
  set the env vars, and redeploy the `alliance` function. The live function lacks the IAP routes until then.
- [ ] **Link the Unity Services cloud project** (Project Settings → Services).
- [ ] **Re-run the player bake** so `iap_rewards.json` ships.
- Known gap: a track or crusade unlock that is redelivered while another screen is open is recorded as a server
  entitlement, but isn't pushed live into campaign state.

## 4. Play Store listing (`Docs/android-release-builds.md`)

Present: 512 px icon (`store-listing/fantasy_kingdom_a/play_store_icon_512.png`) and the legal and support URLs.

- [ ] Feature graphic 1024×500
- [ ] At least 2 phone screenshots (1080×1920 works)
- [ ] Short and full description
- [ ] Content rating questionnaire
- [ ] Data safety form
- [ ] Target audience
- [ ] Ads declaration
- [ ] **Closed test with 12+ testers for 14 days.** New personal developer accounts need this before production. It's
  the longest item here, so start it early.
- [ ] **Decide the upload key before the first upload.** The CI keystore becomes the permanent upload key at that point.
  Keep an offline backup of the keystore and its passwords.

## 5. Decisions only Derek can make

- [ ] **Analytics and crash vendor.** `child_safety.json` has `telemetry.analytics_vendor` and `crash_vendor` set to
  `"none"`, so the game would launch with no crash reports and no funnel data. Options are in
  `Docs/analytics-vendors.md`: Firebase, GameAnalytics, Unity Analytics, Sentry.
- [ ] **Counsel sign-off** on the Data safety answers and the privacy policy for the chosen SDKs.
- [ ] **Confirm the economy numbers.** Placeholder values marked `_invented` are in `Assets/Survival/Resources/Survival/power_packs.json`
  and `runner_balance.json`.
- [ ] **Confirm 13+ with counsel.** The launch is 13+ with parental consent off. Check this especially for Quebec Law 25
  (consent for under-14s); see `Docs/kids-audience.md`.

## 6. Smaller polish

- [ ] Runner barriers still use placeholder art (shaded primitives), per `Assets/Survival/Unity/Runner/RunnerLevelView.Barriers.cs:13`.
- [ ] Chat moderation has no reviewer UI. Mutes are set directly via `players.chat_muted_until`.
- [ ] **Only if iOS is in launch scope:**
  - `Backend/alliance/src/appstore.mjs` is a stub that returns `501`.
  - The App Store id is `id0000000000` in `ota/remote_config.json` and `Assets/Survival/Resources/Ota/remote_config.default.json`.
  - No iOS build target exists in CI.

---

## Suggested order

1. Branch, commit and PR the uncommitted work. Fix the line-ending test failures and get a green CI run.
2. Add the Unity license secret and switch on the workflows.
3. Deploy the backend migrations and redeploy the function.
4. Set up the Play Console products, prices, service account and RTDN.
5. Do the store listing, then start the 14-day closed test.
6. Pick an analytics and crash vendor and wire it in while the test runs.
