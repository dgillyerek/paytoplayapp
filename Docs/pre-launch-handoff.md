# Kingdom Defense (`fantasy_kingdom_a`) — Pre-Launch Handoff

**Date:** 2026-11-30  
**Target:** Android 13+ (`teen_plus`) soft launch (`CA`, `PH`, `AU`, `NZ`) — `com.brightmoatstudios.kingdomdefense`  
**Git baseline:** `main` @ `518f14bb` (`Merge pull request #239 from dgillyerek/fix/nightfang-foes-portrait-fit`) with **142 uncommitted working-tree paths** (137 modified/deleted, 5 untracked)  
**Test baseline:**
- Backend (`cd Backend/alliance && npm test`): **84 pass, 0 fail, 2 skipped** (`iap_pg.test.mjs` and `save_pg.test.mjs` skip unless `IAP_TEST_DATABASE_URL` / `SAVE_TEST_DATABASE_URL` are set).
- Domain (`dotnet test tests/Survival.Domain.Tests`): **32 failures** observed across 3 buckets:
  1. Runner balance & simulation regressions (`RunnerBalanceTests` — 4 failures incl. 156 golden-snapshot diffs; `RunnerTests`, `RunnerBossQuakeTests`, `RunnerCapMeleeBossTests`, `RunnerWalkOnSpawnTests`, `RunnerEveryoneAttacksTests`, `RunnerPickupPopupTests`).
  2. Stale roster assertion (`ThemeARosterTests.One_character_demo_scenes_are_gone_and_only_the_battle_and_play_remain` — `Ashwyrm actor kept`).
  3. Windows CRLF / line-ending & MD5 fragility (`OtaTests` ×8, `RemoteBalancePaceTests` ×1, `ThemeAProjectSettingsTests` ×3, plus 9 `*AttackTests` / `*MotionTests` / `*NoCapeTests` MD5 mismatches).

---

## P0 — Hard Launch Blockers (Must Fix Before Shipping)

### 1. Store, IAP & Monetization
- [ ] **Gate `"SANDBOX · no real charge"` banner on `IsSandbox` across all store sheets:** Only `Assets/Survival/Unity/SurvivalMerchantView.cs:209-213` checks `_hook.Store.Purchases.IsSandbox`. The banner currently shows unconditionally in live release builds on:
  - `Assets/Survival/Unity/SurvivalHookView.cs:1430` (Gem Shop)
  - `Assets/Survival/Unity/SurvivalHookView.TempBuilder.cs:48` (Temp Builder — only hidden in child mode)
  - `Assets/Survival/Unity/SurvivalCampaignView.cs:1249` (Recruit) and `:1358` (Power Packs)
  - `Assets/Survival/Unity/RewardTrackScreen.cs:66` (Kingdom Path)
  - `Assets/Survival/Unity/SurvivalCampaignView.Crusade.cs:157` (Crusade Banner)
- [ ] **Fix duplicate `UnityIapStore` subscription across `Splash` → `Play`:** `Assets/Survival/Unity/SurvivalBootstrap.cs:178-246` attaches `UnityIapStore` to the singleton `UnityIAPServices.StoreController()` during `Splash.unity` and never unsubscribes before loading `Play.unity` (`SurvivalBootstrap.cs:429`), leaving an orphaned listener bound to Splash's destroyed `MonoBehaviour` (plus a second listener attached on `Play`).
- [ ] **Display store localized prices instead of placeholder USD copy:** `PurchaseService.LocalizedPrice()` (`Assets/Survival/Runtime/Iap/PurchaseService.cs:180`) and `UnityIapStore.LocalizedPrice()` (`Assets/Survival/Unity/Iap/UnityIapStore.cs:112`) have zero callers. Store UIs display static strings from `Assets/ThemePack/fantasy_kingdom_a/store/products.json:2-19` (`"_prices": "PLACEHOLDER PRICES pending Derek"`, `"store": "sandbox"`).
- [ ] **Wire non-consumable entitlement restore & server entitlement sync:** `PurchaseService.Restore()` (`PurchaseService.cs:222`), `PurchaseService.Entitlements` (`PurchaseService.cs:155,256-259`), and `GET /v1/iap/entitlements` (`Backend/alliance/src/index.mjs:173`, `iap.mjs:119-122`) are never read/called by UI or gameplay. `sku.track_premium`, `sku.track_royal`, `sku.track_royal_upgrade`, and `sku.pass_season` do not restore into `RewardTrack` / `CrusadeBanner`, and there is no **Restore Purchases** UI button.
- [ ] **Set up Google Play Console app, SKUs, GCP API & RTDN Pub/Sub (`Docs/IAP.md:61-71`, `Docs/android-release-builds.md:55-67`):**
  - Create app `com.brightmoatstudios.kingdomdefense` and lock Play App Signing upload key.
  - Create all 15 managed one-time SKUs (`hard_s`, `hard_m`, `starter_pack`, `merchant_bundle`, `temp_builder`, `power_t1..power_t6`, `track_premium`, `track_royal`, `track_royal_upgrade`, `pass_season`) with finalized CA/PH/AU/NZ prices.
  - Link GCP service account, enable Google Play Android Developer API, and create Pub/Sub topic + push subscription to `/v1/iap/rtdn`.
- [ ] **Reconcile SKU catalog mismatches & entitlement expiration:**
  - `Assets/Survival/Resources/Survival/iap.json` defines 6 orphaned SKUs absent from `products.json` / `iap_rewards.json` / `stores.json` (`sku.energy_s`, `sku.energy_m`, `sku.energy_l`, `sku.hard_l`, `sku.hard_xl`, `sku.speedup_bundle`), while `sku.merchant_bundle` and `sku.temp_builder` are absent from `iap.json`.
  - `sku.temp_builder` and `sku.pass_season` are `"consumable"` in `iap_rewards.json:9,16-19` yet write permanent rows to `player_entitlements` with no `expires_at` column (`Backend/schema/004_purchases.sql:44-51`, `Backend/alliance/src/iap_repo.mjs:18-21,77`); owning both `track_royal` and `track_royal_upgrade` overwrites `purchase_id` and breaks refund revocation.

### 2. Cloud Save, Account Identity & Networking
- [ ] **Sync `CampaignSession` in Cloud Save:** `Assets/Survival/Unity/CloudSave/SurvivalCloudSave.cs:45,117,138` passes `null` for `campaign` on `Bind`, `OnResume`, and `Push`. Wallet (Gems, Gold, Food, Wood, Hero Tomes, War Banners), Heroes, Runner progress, Kingdom Path claims, and one-time IAPs are never saved or restored.
- [ ] **Fix refund clawback bypasses & lost campaign fields:**
  - `Backend/alliance/src/save_repo.mjs:58-65` skips `mergeBlobs` on non-conflict `PUT /v1/save` and drops `clawedBack`; client `CloudSaveDocument.Parse` drops `clawedBack` and `CloudSaveMerge.MergeWallet` (`Assets/Survival/Runtime/CloudSave/CloudSaveMerge.cs:343-364`) takes `Math.Max`, restoring refunded currency on next `PUT`.
  - `save_repo.mjs:76-84` marks clawbacks applied even when no cloud save row exists yet (`noSave: true`), losing the clawback if the first `PUT` comes later.
  - `save.mjs:341-349` / `iap.mjs:145-151` catch clawback DB errors and still return HTTP `200` to Pub/Sub, preventing retries.
  - `CloudSaveMerge.RebuildCampaign` (`CloudSaveMerge.cs:136-238`) drops `track_claimed` and `chapter_chests`.
- [ ] **Fix language switch breaking all online networking:** `Assets/Survival/Unity/Kids/SettingsScreen.cs:179` reloads the active scene without clearing static `AllianceClient.Net` (`Assets/Survival/Unity/AllianceClient.cs:30`) in `SurvivalCampaignView.OnDestroy()`. `EnsureAllianceNet()` (`SurvivalCampaignView.AllianceNet.cs:71`) returns early, leaving `UnityAllianceTransport._runner` pointing at a destroyed `MonoBehaviour` (`MissingReferenceException` on all alliance/world/save/deletion calls).
- [ ] **Move `AllianceClient.DefaultApi` off ephemeral Neon branch hostname:** `Assets/Survival/Unity/AllianceClient.cs:15` hardcodes `https://br-summer-firefly-b8or37b8-alliance.compute.c-14.us-east-1.aws.neon.tech` instead of a studio-controlled domain (e.g., `api.brightmoatstudios.com`).
- [ ] **Add platform account recovery & web deletion backend:** Accounts use only a `PlayerPrefs` GUID (`SurvivalCampaignView.AllianceNet.cs:89-95`) with no Google Play Games sign-in/recovery (reinstall orphans saves and alliances), and `Backend/alliance/` has no web deletion endpoint or recovery mechanism behind `https://brightmoatstudios.com/delete.html` (`Assets/ThemePack/fantasy_kingdom_a/kids/child_safety.json:77`).

### 3. Production Backend Deployment, Infrastructure & Scaling
- [ ] **Apply migrations `004–009` to Neon `main` & redeploy `Backend/alliance`:** `004_purchases.sql` through `009_indexes.sql` are not applied on Neon `main` (`Docs/IAP.md:41-46`, `Docs/CloudSave.md:28-30`), and the live Neon Function lacks IAP, cloud save, child safety, deletion, and moderation routes (`deletion.mjs:9-31` and `safety.mjs:62-63` fail or drop hits if deployed ahead of `004–008`).
- [ ] **Fix `009_indexes.sql` upgrade hazard & missing `ON CONFLICT`:** `Backend/schema/009_indexes.sql:14,16` creates unique indexes on `help_requests` and `alliance_gifts` without prior deduplication, and `Backend/alliance/src/alliance.mjs:181,199` lacks `ON CONFLICT DO NOTHING` (concurrent duplicates throw HTTP `500`).
- [ ] **Set required production environment variables (`Docs/IAP.md:48-58`, `Backend/alliance/src/index.mjs:152-169,206`):** `GOOGLE_PLAY_SERVICE_ACCOUNT_JSON`, `IAP_RTDN_PUSH_TOKEN`, `MODERATION_TOKEN` (≥24 chars), `AUDIENCE_MODE=teen_plus`.
- [ ] **Add backend deploy pipeline, migration runner & DB health/pool guards:** No deploy config/workflow or `schema_migrations` runner exists; `GET /v1/health` (`index.mjs:204`) doesn't query Postgres (`SELECT 1`); `pg.Pool` (`index.mjs:18`) sets `max: 5` with no `connectionTimeoutMillis`, `idleTimeoutMillis`, or `statement_timeout`; and `iap.mjs:5-6` / `moderation.mjs:8` import `../../../Assets/ThemePack/...` outside `Backend/alliance/`.
- [ ] **Eliminate global advisory-lock bottleneck in world polling:** `Backend/alliance/src/world.mjs:148-172` acquires a single global `pg_advisory_xact_lock(4207)` and synchronously settles up to 500 marches on every `world/me`, `world/map` (polled every 10s by `SurvivalWorldView.Online.cs:23,81-96`), `march`, `recall` (acquires twice), and `reports` request. With `pool.max = 5`, 5 concurrent world polls starve all other API routes.

### 4. CI/CD, Play Store Listing & Compliance
- [ ] **Activate GitHub Actions workflows & add Unity license:** Move `ci/github-workflows/android-build.yml` and `ota-content.yml` into `.github/workflows/` (`.github/` does not exist), add `UNITY_LICENSE` or `UNITY_SERIAL` secret (`Docs/android-release-builds.md:36-46`), configure Actions repo permissions, and set `ANDROID_VERSION_NAME_PREFIX=1.0` (`ProjectSettings/ProjectSettings.asset:146` is still `0.1.0`).
- [ ] **Produce Store Listing assets & complete Play Console declarations (`Docs/android-release-builds.md:55-67`):** `store-listing/fantasy_kingdom_a/` contains only `play_store_icon_512.png`. Add `1024×500` feature graphic, ≥2 portrait screenshots, short/full descriptions (`store/listing.json` has none), IARC content rating, Data safety form, ads/AD_ID declarations, and complete the 14-day / ≥12-tester closed test if required.
- [ ] **Reconcile `13+` (`teen_plus`) vs. `Families` docs:** `Docs/android-release-builds.md:83-116` still instructs enrolling in Google Play **Families (under-13)**, contradicting the 2026-11-16 switch to **13+ (`teen_plus`)** in `Docs/kids-audience.md:9-10` and `child_safety.json:6` (also update stale comments in `ci/github-workflows/android-build.yml:172,185` and `AndroidFamiliesManifest.cs:10`).
- [ ] **Complete legal counsel sign-offs:** Publish/verify `privacy.html`, `terms.html`, `delete.html`, and `support@brightmoatstudios.com`; confirm AU under-18 & Quebec Law 25 under-14 rules (`Docs/kids-audience.md:60-66`); confirm retention TTLs for `chat_reports` (`008_moderation.sql:4`) and scrubbed `iap_purchases` (`006_account_deletion.sql:3`); review alliance `display_name` PII handling (`Docs/IAP.md:99`).
- [ ] **Disclose full drop-rate odds for gem-spend random rewards (Apple 3.1.1 / Play Payments Policy):** `Assets/Survival/Runtime/Taps/WishingWell.cs:20-45` (`SurvivalWellView.cs:158` only discloses the 3% jackpot, omitting the 6 weighted outcomes) and `Assets/Survival/Runtime/Taps/CrystalOrb.cs:26-48` (`SurvivalOrbView.cs:253-262` shows zero drop odds).
- [ ] **Pick analytics/crash vendor (or explicitly turn off telemetry) & clean `ProjectSettings.asset`:** `Docs/analytics-vendors.md:3,68-74` is on HOLD (`child_safety.json:53` sets `"none"`, `SurvivalAnalytics.cs` has 0 callers, `Packages/manifest.json` has no crash/analytics SDK), yet `ProjectSettings/ProjectSettings.asset:93` still has `submitAnalytics: 1` (Unity HW stats) and lines `908,915,987,990-992` still carry URP template leftovers (`dots-samples` / `GalaxyGame`).

### 5. Visible Mock UI, Progression Soft-Locks & Repo Health
- [ ] **Replace static mock HUD on `Play` screen:** `Assets/Survival/Unity/SurvivalPlayView.cs:150-258` permanently shows `"Lord Valerian"`, `"Power 128,540 · Lv 23"`, non-interactive `"VIP 3"`, frozen `"Darkness Threat / Ends 1h 27m"`, and `"Sir Aldric / Ready · March"` (and `MakeCollapsible` at `:258` blocks `SurvivalCampaignView.WireHeroesEntry()` at `SurvivalCampaignView.cs:276-283` so tapping Hero Card never opens Heroes).
- [ ] **Fix Seraphine shard dead-end:** Max lifetime shards = **8** (Ch4 boss first-clears only, `BattleCombat.cs:331`; 0 in camps, runner, or reward track) vs **40** to unlock / **10** for 2★ — even if bought with gems, Seraphine is capped at Lv 10 forever.
- [ ] **Fix `EnergySystem` non-regeneration & Bag copy mismatch:** `Assets/Survival/Runtime/Energy/EnergySystem.cs:1-44` starts at 120 and never regenerates (`RegenSecondsPerPoint` unused); `SurvivalWorldView.cs:814` spends energy with no HUD indicator, while `SurvivalCampaignView.AllianceBag.cs:278` displays `"Spend it on the Road"` (Runner does not use energy).
- [ ] **Triage the 142 uncommitted working-tree changes on `main` and fix the 32 failing `.NET` domain tests** (`tests/Survival.Domain.Tests`).

---

## P1 — High-Priority Security, Compliance, UX & Localization Gaps

### Backend Security & Anti-Cheat
- [ ] **Remove client authority over combat & progression stats:** `Backend/alliance/src/index.mjs:123-130` accepts client `power` (≤10M), `heroPower` (≤500K), and `troops` (≤100K); `index.mjs:133-144` allows `POST /v1/profile { "stock": {} }` to wipe lootable stock during inbound raids; `world.mjs:325-335` trusts client to deduct claimed raid losses; `save.mjs:292-338` trusts arbitrary client save values.
- [ ] **Cap `HELP_THANKS_GEMS` & prevent help-request exploits:** `Backend/alliance/src/alliance.mjs:175-204` has no daily limit on `POST /v1/help/request` or `HELP_THANKS_GEMS = 2` (infinite gem farming via alt accounts); requests >24h old remain `open=true` forever blocking `task_key` reuse; `POST /v1/help/give` executes up to 50 unbatched DB queries outside a transaction.
- [ ] **Fix world troop healing, combat & pagination bugs (`Backend/alliance/src/world.mjs`):** Reset `troops_at` after battle losses, sends, and returns (`:134-146,165,213-224,293`); recalculate gather `rate`/`take`/`gather_until` on defender loss (`:117`); re-check alliance on castle attack arrival (`:134-146`); lock/dedup `ensurePlaced()` (`:175-196`); reject `null`/`""` instead of coercing to `(0,0)` (`:204,238,266`); fix `after` pagination skipping >50 new rows (`world.mjs:320-323`, `safety.mjs:78-80`); acquire lock `4207` in `deletePlayer` (`deletion.mjs:44-54`).
- [ ] **Harden IAP anti-fraud & RTDN:** Prevent unlimited non-consumable `purchase_token` sharing across accounts (`Backend/alliance/src/iap_repo.mjs:64-67`), honor/validate `quantity` (`iap.mjs:38-45,101-102`), server-consume consumables (`:113-115`), and switch RTDN auth from URL `?token=` (`iap.mjs:124-129`, `index.mjs:217`) to Pub/Sub OIDC Bearer JWT verification.
- [ ] **Harden auth, rate limiting & CORS (`Backend/alliance/src/index.mjs`):** Require stronger `deviceId` entropy / challenge (`:104-115`), stop trusting spoofable leftmost `X-Forwarded-For` (`:73-78`), make `limited()` atomic and `await` `sweepRateHits()` (`:80-100`), don't spawn 6 permanent `world_nodes` on unverified signups, rate-limit `/v1/iap/rtdn` and `/v1/mod/*`, and restrict wildcard CORS (`:31-33`) on admin routes.

### Child Safety & Moderation
- [ ] **Close server-side `under13` & `unknown` audience bypasses:** `index.mjs:179-185` deletes/randomizes `device_hash`, allowing same `deviceId` to re-signin as `unknown`; `audience.mjs:17` does not block `age_band='unknown'` in `teen_plus`, and world/alliance/help/gifts/profile endpoints never check `blockedByAudience`; `deletion.mjs:29-31` leaves `last_seen`/`shield_until`/`troops_at`/`created_at` unscrubbed.
- [ ] **Close chat filter & name bypasses:** Validate `PRESET` against the 8 allowed preset IDs and `SAFE_NAME` against `ChatSafety` word lists (`Backend/alliance/src/safety.mjs:10-11,92,117`), filter `players.display_name` and `alliances.name`/`tag` (`index.mjs:122,128`, `alliance.mjs:86-92`), block `unknown` upgrading to `presets` (`safety.mjs:114`), escape `<` in chat sender `m.Name` (`SurvivalCampaignView.AllianceNet.cs:309`), and add NFKD/homoglyph/punctuation normalization (`moderation.mjs:10-35`).
- [ ] **Replace starter profanity list:** `Assets/ThemePack/fantasy_kingdom_a/kids/chat_filter.json:3` has only 41 starter words and is explicitly flagged for replacement with a vetted multilingual list (`Docs/kids-audience.md:44`).
- [ ] **Fix moderation `bigint` bug & workflow gaps:** `POST /v1/mod/resolve` (`Backend/alliance/src/moderation.mjs:59`) rejects string `chat_reports.id` from `pg` with `400`; `mute_*` doesn't delete offending messages; add `UNIQUE (reporter_id, message_id)` (`safety.mjs:130`) to stop report spam; build reviewer UI (`Docs/kids-audience.md:47`).
- [ ] **Fix client report UI & age-band error handling:** Wire `AllianceSafetyClient.ReportReasons` instead of hardcoding `"other"` (`SurvivalCampaignView.AllianceNet.cs:460`), allow reporting/blocking outside the last 7 chat messages (Members list / World Map), and don't run `ApplyPolicy` on failed `SetAgeBand` (`AllianceNet.cs:109`).

### Essential Player UX, Alliance & Progression
- [ ] **Complete Alliance UX & sync:** Add **Leave Alliance** UI (`AllianceService.Leave()` is unused), Kick / Promote / Demote / Invite / Join-Request UI (fix dead `INVITE ONLY` button & R5 TOCTOU races in `alliance.mjs:119-145` & `deletion.mjs:34-42`), player rename UI (all 13+ users default to `"Survivor"`, `AllianceNet.cs:102`), `ScrollRect` on Members list (`SurvivalCampaignView.AllianceBag.cs:215-244`), and cursor advancement using server `lastId` (`AllianceService.cs:176-186`).
- [ ] **Complete Settings, Audio, IAP errors & 401 recovery:** Expose `AudioSettingsModel` (`MusicVolume`/`SfxVolume`/`Muted`), Support contact link, App Version / Player ID / Credits, and Restore Purchases in `Assets/Survival/Unity/Kids/SettingsScreen.cs:70-133`; fix deletion failing if `SessionToken` is null/401 (`SettingsScreen.cs:261-265`); surface `outcome.Error` on store screens; push Cloud Save after IAP; auto-re-sign-in on HTTP `401` (`AllianceService.cs:299-303`).
- [ ] **Button up stubbed / unfinished gameplay systems:**
  - Wire FTUE UI (`Assets/Survival/Runtime/Ftue/FtueSystem.cs:1-19` stub; `AdvanceTo()` never called; 20 `ftue.*` strings unused).
  - Replace Dark Keep `StubResolvePve()` (`SurvivalWorldView.cs:923`, `BattleSystem.cs:13`) with a real battle.
  - Extend quests past Castle Lv 10 (`Assets/Survival/Resources/Survival/quests.json:216-228`) to match Castle Lv 20, give Forge (`building.workshop`) / Research (`research.json`) / `events.json` real function or hide/defer them, address free campaign Day ~16 / Ch 4 stall (`Docs/battle_campaign.md:36`), and sync `CrusadeBanner`/`DailyLogin`/`TrophyHall`/`WishingWell`/`CrystalOrb` saves to cloud.

### Localization & Fonts
- [ ] **Add missing required strings:** `kids.age_gate.month.1..12` (`Assets/Survival/Unity/Kids/AgeGateScreen.cs:69`) and `reward_track.title` (`Assets/Survival/Unity/RewardTrackScreen.cs:63`) are missing from `en.json` and all 16 translations.
- [ ] **Localize remaining key families & hardcoded English:** `kids.chat.preset.*`, `alliance.error.*`, `world.online.err.*`, `world.reports.<kind>`, `iap.*`, `flavor.splash.caption`, `battle.loading.vs` (`BattleFlowScreen.cs:106` hardcodes `"VS"`), `OtaContent.cs:297-301`, `RunnerBootProgress.cs:118-127`, `"FREE"` / `"RETREAT"` / `"RESTART"`, and remove stale `"Coming soon."` from `alliance.help.body` in `en.json` & translations.
- [ ] **Fix `StartsWith("Ends ")` bug & translation gaps:** Fix `SurvivalPlayView.cs:724-726` assuming English `"Ends "`, fill missing/English keys in `de`/`nl`/`id`/`ja`/`ko`/`zh-*` (30–57 missing keys per locale), decide on `fil`/`tl` for PH, and verify Android 12–16 CJK/Cyrillic/Vietnamese font rendering (`SurvivalVisuals.cs:41-69`).

---

## P2 — Polish, Art/Build Hygiene & Verification

- [ ] **Replace placeholder art:** Runner barriers (`RunnerLevelView.Barriers.cs:13,109-178`) & lane hazards (`RunnerLevelView.Hazards.cs`), Village Gold Mine reusing `node_gold.png` (`pack.json:88`), Malzareth camp reusing `camp_undead.png` (`pack.json:126`), non-layered adaptive icon foreground (`Docs/android-release-builds.md:76-79`), and remaining code-kit UI sprites (`plate`, `chip`, `bar_*`, FX).
- [ ] **Graduate `art/preview_new_chars/` & trim bake bloat:** Move `Seraphine`, `Kaelen`, `Vorgath`, `Malzareth` off `NewCharsPreview.BuildUnit()` (`NewCharActor.cs:11,67`), include them in `PlayerBakeManifest.All` (`PlayerBakeManifest.cs:242`), exclude `art/preview_new_chars`, the reference mock PNG, and store icons from `RawFileExcludedDirs` (`PlayerBakeManifest.cs:27-31`) to reclaim **37.59 MB (~48%)** of raw `.bytes` bake bloat, and prune unused FBXs/clips.
- [ ] **Verify OTA & Play In-App Updates on a built `.aab` (`Docs/OTA.md:254-264`):** Test Addressables download, offline fallback, Play Immediate Update (`InAppUpdate.cs`), wire or remove dead `OtaRuntime` flags/events/offers (`OtaRuntime.cs:25-84`), and automate DigitalOcean Spaces CDN cache purge in `scripts/ota/publish_*.sh` / `ota-content.yml`.
- [ ] **Build & runtime polish:** Check `androidMaxAspectRatio: 2.1` (`ProjectSettings.asset:166`) on 20:9/21:9 phones, consider `AndroidMinifyRelease: 1` (`ProjectSettings.asset:293`), guard ~150+ unguarded `Debug.Log` calls & PlayerPrefs `alliance.api` override (`AllianceClient.cs:24`) with `UNITY_EDITOR || DEVELOPMENT_BUILD`, and disable battle debug keyboard controls (`LockedBattleCamera.cs:248-405`) in release builds.
- [ ] **Finalize balance/economy numbers & update stale docs:** Confirm `_invented` rates in `power_packs.json:6`, `runner_balance.json:2`, and `Docs/runner_balance.md:278,375-387`; update stale docs (`Assets/Survival/README.md`, `Docs/battle_campaign.md:9`, `Docs/IAP.md`, `Docs/CloudSave.md`, `Docs/OTA.md`, `Docs/analytics-vendors.md:73`, `Docs/audio-credits.md`); clean up 18 unreachable audio clips and Vorgath's reused Ironhowl SFX (`audio.json:62-66,93-107,204`).

---

## Explicitly Deferred (Post-Android Soft Launch)

- **iOS Launch:**
  - `Backend/alliance/src/appstore.mjs:1-15` is a `501 app_store_not_enabled` stub (plus missing App Store Server Notifications v2).
  - `Assets/Survival/Unity/Iap/SurvivalPurchases.cs:58-62` silently forces iOS release builds to free `SandboxPurchaseService` unless `SURVIVAL_REAL_IAP` is defined.
  - `Assets/Survival/Resources/Ota/remote_config.default.json:15` & `ota/remote_config.json:15` use placeholder `id0000000000`.
  - iOS signing, icons, launch screens (`ProjectSettings.asset`), `PrivacyInfo.xcprivacy`, CI/OTA workflows, and `SettingsScreen.cs:292` `Application.Quit()` replacement are not configured.
- **Under-13 `families` Mode Flip:**
  - Requires replacing `NoConsentProvider` / `NoParentalConsent` stubs and hardcoded `consentGranted: true` (`CloudSaveSync.cs:274`) with real Verifiable Parental Consent, Families-approved analytics/crash SDKs, Play Families enrollment, and `*.v2-families.md` compliance updates.

---

## Recommended Parallel Workstreams & Verification

1. **Track 1 — Repo Hygiene & `.NET` Tests:** Review/commit or discard the 142 dirty working-tree changes on `main`; fix Windows CRLF/MD5 test fragility and investigate the `RunnerBalanceTests` / `RunnerTests` / `ThemeARosterTests` regressions.
2. **Track 2 — Unity Client P0/P1:** Fix IAP sandbox banner, Splash→Play listener leak, `LocalizedPrice()`, `Restore()` + entitlements sync, `SurvivalCloudSave` (`campaign` + `clawedBack` + `RebuildCampaign`), language-switch `AllianceClient.Net` reset, static mock HUD (`SurvivalPlayView`), Seraphine/Energy soft-locks, Settings controls, and critical localization gaps.
3. **Track 3 — Backend Security, Scaling & Neon Deploy:** Harden anti-cheat/auth/rate-limiting/chat safety/clawback/moderation, fix world lock `4207` bottleneck, add `ON CONFLICT` + migration runner + DB health check + pool timeouts, apply `004–009` to Neon `main`, set secrets, and deploy to a studio-owned custom domain.
4. **Track 4 — Store, CI/CD, Legal & Telemetry Decisions:** Move workflows to `.github/workflows/`, add `UNITY_LICENSE`, pick analytics/crash vendor (or disable `submitAnalytics`), create Play Console app + 15 SKUs + RTDN + store graphics/copy, and complete counsel sign-offs.

### Verification Commands
```bash
# Domain + Backend unit tests
./scripts/test.sh

# Domain tests individually
dotnet test tests/Survival.Domain.Tests --nologo

# Backend unit tests + Postgres integration tests (against Neon test branches)
cd Backend/alliance
npm test
IAP_TEST_DATABASE_URL=... node --test test/iap_pg.test.mjs
SAVE_TEST_DATABASE_URL=... node --test test/save_pg.test.mjs
```
