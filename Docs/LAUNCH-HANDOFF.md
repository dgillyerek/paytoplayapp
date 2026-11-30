# Kingdom Defense launch handoff

**Date:** 2026-11-30
**Audience:** 13+ Android soft launch (`teen_plus`) in Canada, the Philippines, Australia, and New Zealand.
**Package:** `com.brightmoatstudios.kingdomdefense`
**Status:** Code and docs that do not need accounts are in the working tree. They are not committed. Production billing, the Play listing, and Neon main are waiting on final approval.

Do not enroll this launch in Google Play Families. Under-13 players are blocked and their data is deleted. The Families flip stays in `Docs/kids-audience.md`.

## What landed

### Paid screens

"SANDBOX · no real charge" is drawn only when `ISkuPurchaseService.IsSandbox` is true.

- Gem Shop, Power Packs, reward track, Crusade Banner, temporary builder.
- Recruit spends gems, so that line was removed from the recruit sheet.
- The merchant already gated its banner and was left as it was.

Editor and dev builds still show the line. A release Android build uses live billing and hides it. A release build whose billing failed to start does not fall back to free grants and does not show the sandbox line.

### Purchases that arrive with nobody waiting

Track passes, the Crusade Banner, and the one-time starter pack used to be stored as server entitlements and not pushed into the live campaign.

`PurchaseService.Unsolicited` now notes the outcome on `SurvivalSession.Entitlements` (`EntitlementInbox`). The campaign view applies it after the save loads, again when the Crusade Banner attaches, and again if another one arrives while playing.

| Server entitlement or product | Live result |
|---|---|
| `ent.track_premium` | `offer.track_premium` marked bought |
| `ent.track_royal` (royal pass or the upgrade SKU) | `offer.track_royal` marked bought |
| `ent.crusade_royal` | Crusade Banner `UnlockPremium` |
| product id ending in `.starter_pack` | `offer.power_starter` marked bought |

Unverified outcomes are ignored. Applying twice is safe. Wallet grants and the temporary-builder hire still go through `HookSession.ApplyUnsolicitedPurchase`.

Test: `Unsolicited_entitlements_open_the_track_the_banner_and_the_starter_pack` in `tests/Survival.Domain.Tests/IapPurchaseTests.cs`.

### 13+ chat

`Assets/ThemePack/fantasy_kingdom_a/kids/chat_filter.json` is shared by the client and `Backend/alliance/src/moderation.mjs`. The list now covers everyday English, Filipino, and Quebec French. The client link rule matches the server: bare IPs and the extra country TLDs are refused before the message is shown.

Reviewer page: `GET /mod` on the alliance function. The moderator pastes `MODERATION_TOKEN` into that page. The token is not in the HTML. Actions are dismiss, delete message, mute 24h, mute 7d. With no token set, `GET /v1/mod/queue` and `POST /v1/mod/resolve` stay 401.

The page is not useful until schema `008_moderation.sql` is on Neon main and the function is redeployed.

### Docs and CI files

- `Docs/android-release-builds.md` — Play Console steps are 13+, not Families.
- `Docs/kids-audience.md` — filter and reviewer page.
- `Docs/IAP.md` — unsolicited unlocks.
- `Docs/CloudSave.md` — apply `009_indexes.sql` with the other migrations.
- `Docs/analytics-vendors.md` — the soft launch is 13+. Vendor choice is still on hold.
- `.github/workflows/android-build.yml` and `ota-content.yml` — copies of `ci/github-workflows/`. Pushing `.github/workflows/` needs the GitHub `workflow` scope. Until that push lands, Actions is not running these files.

## Checks already run

From 2026-11-30, on this working tree:

- `dotnet test tests/Survival.Domain.Tests --filter` for the purchase, chat-filter, Android workflow, and OTA workflow tests: 27 passed.
- `cd Backend/alliance && npm test`: 85 passed, 2 skipped (Postgres tests need `IAP_TEST_DATABASE_URL` and `SAVE_TEST_DATABASE_URL`).

Unity itself was not opened, so the UI scripts were not compiled in the editor. The domain project does not compile `Assets/Survival/Unity`.

## Left alone on purpose

**Cloud-save wallet merge** still takes the higher number per resource (`mergeWallet` in `Backend/alliance/src/save.mjs`). A flat cap would cut off a real offline session. A per-sync cap would still let a modified client climb. Refunds are already stopped from being merged back (`clawedBack`). A real fix is a server-owned gem ledger. Do not "fix" this with a silent clamp.

**First-run tutorial.** `FtueSystem` only stores a step id. Gameplay never advances it. Wiring it needs a design for what each step shows.

**World-map fights.** `BattleSystem.StubResolvePve` records a win and grants the yield. Campaign battles are a separate, real fight. Replacing the map stub needs a design for leaving the map and coming back.

**Account recovery.** The player id is a device GUID. A reinstall is a new account. Consumable gem packs already granted to the old account return `409 owned_by_other_account`. Non-consumables restore as entitlements only, with no wallet re-grant. Sign-in recovery needs a provider account that is not in the repo.

**iOS, analytics, OTA, parental consent.** App Store validation still returns `501 app_store_not_enabled`. Analytics and crash vendors are `"none"`. OTA is on hold; baked content is enough for a first store build. `NoParentalConsent` always declines, which is correct while `audience_mode` stays `teen_plus`.

## Final approval checklist

Do these in order. The prices in `Assets/ThemePack/fantasy_kingdom_a/store/products.json` are still placeholders (`"store": "sandbox"`). `Docs/IAP.md` and `Docs/CloudSave.md` are still marked HOLD until this list is done.

1. **Neon main.** Project `paytoplay-survival`. Apply `Backend/schema/004_purchases.sql` through `009_indexes.sql` on main (`br-summer-firefly-b8or37b8`). 004–008 were documented as applied only on dev branches. `009_indexes.sql` was untracked until this work; it adds uniqueness for open help requests and gifts, not only speed. Then `npm run build` in `Backend/alliance` and redeploy the function. Live host named in `Docs/IAP.md`: `https://br-summer-firefly-b8or37b8-alliance.compute.c-14.us-east-1.aws.neon.tech`.
2. **Function secrets.** `GOOGLE_PLAY_SERVICE_ACCOUNT_JSON` (without it, validate returns 503). `IAP_RTDN_PUSH_TOKEN` (without it, refunds never revoke). `MODERATION_TOKEN`, at least 24 characters. `AUDIENCE_MODE=teen_plus` (this is already the default).
3. **Play Console products.** One-time products whose ids match `products.json` exactly: `hard_s`, `hard_m`, `starter_pack`, `merchant_bundle`, `temp_builder`, `power_t1`–`power_t6`, `track_premium`, `track_royal`, `track_royal_upgrade`, `pass_season`, each prefixed with `com.brightmoatstudios.kingdomdefense.`. Set real prices for CA, PH, AU, NZ. Point real-time developer notifications at `https://<function-host>/v1/iap/rtdn?token=<IAP_RTDN_PUSH_TOKEN>`.
4. **Play listing, as a 13+ game.** Feature graphic 1024×500, at least two phone screenshots, short and full description, IARC content rating, ads declaration "no", advertising-ID declaration "no". Target audience 13–15, 16–17, 18+ only. Data safety: device-generated account id, guild display name, chat, cloud save, purchase history. No analytics until a vendor is chosen. In the Unity Dashboard, turn off IAP "Developer Data" collection before the store build. Privacy, terms, deletion, and support URLs are already in `Docs/android-release-builds.md`. Counsel still reviews privacy for the four launch countries, including Australia under 18 and Quebec under 14.
5. **CI.** Confirm `UNITY_LICENSE` or `UNITY_SERIAL` is set. Push `.github/workflows/` once the GitHub login has the `workflow` scope. A new personal Play account needs a closed test with at least 12 testers for 14 days before production.
6. **Chat ops.** After the redeploy, open `https://<function-host>/mod` and confirm the queue loads. Someone has to be able to resolve reports before free-text guild chat is on for real players.

## Key files

| What | Where |
|---|---|
| Sandbox line | `Assets/Survival/Unity/SurvivalHookView.cs`, `SurvivalHookView.TempBuilder.cs`, `SurvivalCampaignView.cs`, `SurvivalCampaignView.Crusade.cs`, `RewardTrackScreen.cs` |
| Unlock inbox | `Assets/Survival/Runtime/Iap/EntitlementInbox.cs` |
| Wired from | `Assets/Survival/Unity/SurvivalBootstrap.cs`, `SurvivalCampaignView.cs`, `SurvivalCampaignView.Crusade.cs` |
| Chat list | `Assets/ThemePack/fantasy_kingdom_a/kids/chat_filter.json` |
| Client link rule | `Assets/Survival/Runtime/Kids/ChatFilter.cs` |
| Reviewer page | `Backend/alliance/src/moderation.mjs` (`moderationReviewPage`), routed in `Backend/alliance/src/index.mjs` |
| Schemas | `Backend/schema/004_purchases.sql` through `009_indexes.sql` |
