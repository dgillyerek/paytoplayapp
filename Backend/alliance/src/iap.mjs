// Real-money purchases: receipt validation, idempotent recording, server-side grants, refunds (RTDN).
// The client never decides what a purchase is worth: grants come from the theme pack's iap_rewards.json, looked up
// here by store product id (products.json). One purchase token is redeemed once (UNIQUE (store, purchase_token)).
import crypto from "node:crypto";
import productsJson from "../../../Assets/ThemePack/fantasy_kingdom_a/store/products.json" with { type: "json" };
import rewardsJson from "../../../Assets/ThemePack/fantasy_kingdom_a/store/iap_rewards.json" with { type: "json" };
import { GooglePlayError } from "./googleplay.mjs";
import { AppStoreNotEnabled } from "./appstore.mjs";
import { FAMILIES, blockedByAudience } from "./audience.mjs";

export const DEFAULT_PACKAGE = "com.brightmoatstudios.kingdomdefense";
export const STORES = ["google_play", "app_store"];

/**
 * Pack SKUs that fan out alliance_gifts to guildmates on a fresh validated purchase.
 * Claimed via the existing GET/POST /v1/gifts flow (same table as help_thanks).
 * Includes: starter + power ladder, featured hero bundles, live-event packs.
 * Does not include: gem packs, track/crusade passes, skins, temp builder, merchant bundle, Royal Charter.
 */
export function isPackSku(sku) {
  if (typeof sku !== "string") return false;
  if (sku === "sku.starter_pack") return true;
  if (/^sku\.power_t[1-6]$/.test(sku)) return true;
  if (sku.startsWith("sku.hero_bundle_")) return true;
  if (sku.startsWith("sku.event_") && sku.endsWith("_pack")) return true;
  return false;
}

/** productId → { sku, productId, type, consumable, subscription, grants, entitlements }. Throws when a product has no reward row (or vice versa). */
export function buildCatalog(products = productsJson, rewards = rewardsJson) {
  const bySku = new Map();
  for (const r of rewards.rewards || []) {
    if (r.type !== "consumable" && r.type !== "non_consumable" && r.type !== "subscription") throw new Error(`iap_rewards: ${r.sku} bad type ${r.type}`);
    for (const [k, v] of Object.entries(r.grants || {})) if (!Number.isInteger(v) || v < 0) throw new Error(`iap_rewards: ${r.sku} grant ${k} must be a non-negative integer`);
    bySku.set(r.sku, r);
  }
  const byProduct = new Map();
  for (const p of products.products || []) {
    const r = bySku.get(p.sku);
    if (!r) throw new Error(`iap_rewards: no reward row for ${p.sku}`);
    byProduct.set(p.product_id, Object.freeze({ sku: p.sku, productId: p.product_id, type: r.type, consumable: r.type === "consumable", subscription: r.type === "subscription",
      grants: Object.freeze({ ...(r.grants || {}) }), entitlements: Object.freeze([...(r.entitlements || [])]) }));
    bySku.delete(p.sku);
  }
  if (bySku.size) throw new Error(`iap_rewards: rows with no product: ${[...bySku.keys()].join(", ")}`);
  return byProduct;
}

/** Google Play verifier: ProductPurchase or SubscriptionPurchase → { state: purchased|pending|cancelled|expired|mismatch, ... }. Absent ints mean 0 (proto3 JSON). */
export function googleVerifier(client, packageName = DEFAULT_PACKAGE, nowMs = () => Date.now()) {
  return async ({ productId, purchaseToken, subscription = false }) => {
    if (subscription) {
      const p = await client.getSubscriptionPurchase(packageName, productId, purchaseToken);
      const expiryMs = p.expiryTimeMillis ? Number(p.expiryTimeMillis) : 0;
      const paymentState = p.paymentState;
      const expired = expiryMs > 0 && expiryMs <= nowMs();
      const state = expired ? "expired" : paymentState === 0 ? "pending" : "purchased";
      return {
        state, raw: p, orderId: p.orderId ?? null,
        purchasedAt: p.startTimeMillis ? new Date(Number(p.startTimeMillis)).toISOString() : null,
        expiresAt: expiryMs > 0 ? Math.floor(expiryMs / 1000) : null,
        consumed: false, acknowledged: (p.acknowledgementState ?? 0) === 1,
        acknowledge: () => client.acknowledgeSubscription(packageName, productId, purchaseToken),
      };
    }
    const p = await client.getProductPurchase(packageName, productId, purchaseToken);
    const ps = p.purchaseState ?? 0;
    const state = p.productId && p.productId !== productId ? "mismatch" : ps === 0 ? "purchased" : ps === 2 ? "pending" : "cancelled";
    return {
      state, raw: p, orderId: p.orderId ?? null,
      purchasedAt: p.purchaseTimeMillis ? new Date(Number(p.purchaseTimeMillis)).toISOString() : null,
      expiresAt: null,
      consumed: (p.consumptionState ?? 0) === 1, acknowledged: (p.acknowledgementState ?? 0) === 1,
      acknowledge: () => client.acknowledge(packageName, productId, purchaseToken),
    };
  };
}

/** App Store verifier (stub until the App Store Server API is wired; see appstore.mjs). */
export function appStoreVerifier(client) {
  return async ({ signedTransaction, transactionId }) => client.verifyTransaction(signedTransaction, transactionId);
}

/** Keep only the purchase-state fields of Google's answer: nothing about the buyer (COPPA / Play Families). */
export const PAYLOAD_FIELDS = ["orderId", "purchaseState", "consumptionState", "acknowledgementState", "purchaseTimeMillis", "purchaseType", "quantity", "paymentState", "startTimeMillis", "expiryTimeMillis", "autoRenewing", "cancelReason"];
export const minimalPayload = (raw) => Object.fromEntries(PAYLOAD_FIELDS.filter((k) => raw && raw[k] !== undefined).map((k) => [k, raw[k]]));
export const AGE_BANDS = ["under13", "13plus", "unknown"];

const str = (v, max) => (typeof v === "string" && v.length > 0 && v.length <= max && !/[\u0000-\u001f]/.test(v) ? v : null);
const reply = (status, body) => ({ status, body });
const granted = (item, rec, expiresAt = null) => reply(200, { status: "granted", sku: item.sku, productId: item.productId, consumable: item.consumable, subscription: item.subscription,
  grants: rec.grants, entitlements: rec.entitlements, fresh: rec.outcome === "new", restored: rec.outcome === "restored",
  firstBonus: !!rec.firstBonus, purchaseId: rec.purchaseId,
  ...(expiresAt != null ? { expiresAt } : {}) });

/** Gem packs (sku.hard_*): double res.hard on that account's first purchase of each pack. */
export const isGemPackSku = (sku) => typeof sku === "string" && sku.startsWith("sku.hard_");
export function withFirstBuyGemBonus(grants, { firstBuy, sku }) {
  if (!firstBuy || !isGemPackSku(sku) || !grants || !Number.isInteger(grants["res.hard"]) || grants["res.hard"] <= 0) {
    return { grants: { ...(grants || {}) }, firstBonus: false };
  }
  return { grants: { ...grants, "res.hard": grants["res.hard"] * 2 }, firstBonus: true };
}

/**
 * The purchase service, independent of HTTP and Postgres. repo: see iap_repo.mjs (pg) / test/memory_repo.mjs.
 * verifiers: { google_play, app_store } async ({ productId, purchaseToken, signedTransaction, transactionId }) → result.
 */
export function createIap({ repo, verifiers, catalog = buildCatalog(), packageName = DEFAULT_PACKAGE, rtdnToken = "", onRevoked = null, onPackGranted = null, log = console,
  audience = FAMILIES, ageBandOf = null }) {
  async function validate(player, b) {
    // teen_plus (13+ audience): an account marked under13 cannot buy. 13plus and unknown are not blocked here (the client's
    // age gate runs before any purchase; Families keeps its previous behavior: gating is the client's parental gate).
    if (ageBandOf && blockedByAudience(audience, await ageBandOf(player))) return reply(403, { error: "audience_13plus_only" });
    const store = STORES.includes(b?.store) ? b.store : null;
    const productId = str(b?.productId, 200);
    if (!store || !productId) return reply(400, { error: "bad_request" });
    const item = catalog.get(productId);
    if (!item) return reply(400, { error: "unknown_product" });
    const token = store === "google_play" ? str(b.purchaseToken, 2048) : str(b.transactionId, 200);
    if (!token) return reply(400, { error: "bad_request" });

    const existing = await repo.findPurchase(store, token);
    if (existing && ["refunded", "voided", "cancelled"].includes(existing.state)) return reply(200, { status: "rejected", reason: existing.state });
    if (existing && existing.product_id !== productId) return reply(200, { status: "rejected", reason: "product_mismatch" });

    let v;
    try {
      v = await verifiers[store]({ productId, purchaseToken: token, signedTransaction: str(b.signedTransaction, 12000), transactionId: token, subscription: item.subscription });
    } catch (e) {
      if (e instanceof AppStoreNotEnabled) return reply(501, { error: e.code });
      if (e instanceof GooglePlayError && e.code === "invalid_token") return reply(200, { status: "rejected", reason: "invalid_token" });
      log.error?.("iap verify failed", e?.code || "", e?.message || e);
      return reply(503, { error: "verify_unavailable" }); // keep the order open on the device; it retries
    }

    if (v.state === "mismatch") return reply(200, { status: "rejected", reason: "product_mismatch" });
    if (v.state === "expired") {
      if (existing) await repo.revoke(store, token, "expired");
      return reply(200, { status: "rejected", reason: "expired" });
    }
    if (v.state === "cancelled") {
      if (existing) await repo.setState(store, token, "cancelled");
      return reply(200, { status: "rejected", reason: "cancelled" });
    }
    // First purchase of each gem pack doubles gems. Pending rows store the undecided grant; we re-check at grant time.
    const priorGem = isGemPackSku(item.sku) ? await repo.hasSkuGrant(player.id, item.sku) : false;
    const bonus = withFirstBuyGemBonus(item.grants, { firstBuy: !priorGem, sku: item.sku });
    const row = { playerId: player.id, store, productId, sku: item.sku, token, orderId: v.orderId, consumable: item.consumable,
      purchasedAt: v.purchasedAt, payload: minimalPayload(v.raw), grants: bonus.grants, entitlements: item.entitlements, firstBonus: bonus.firstBonus };
    if (v.state === "pending") {
      await repo.recordPending(row);
      return reply(200, { status: "pending" });
    }
    // Consumed with no record of ours: redeemed somewhere that skipped this server. Never grant it.
    if (v.consumed && !existing) return reply(200, { status: "rejected", reason: "already_consumed" });

    const rec = await repo.recordGrant(row);
    if (rec.outcome === "revoked") return reply(200, { status: "rejected", reason: rec.state });
    if (rec.outcome === "other_player") return reply(409, { error: "owned_by_other_account" });
    if (!item.consumable && !v.acknowledged && v.acknowledge) {
      await v.acknowledge().catch((e) => log.warn?.("iap acknowledge failed", e?.message || e));
    }
    // Fresh pack purchase → fan out guild gifts (idempotent source pack:<purchaseId>:<recipient>).
    if (rec.outcome === "new" && isPackSku(item.sku) && onPackGranted) {
      try {
        await onPackGranted({ playerId: player.id, purchaseId: rec.purchaseId, sku: item.sku });
      } catch (e) {
        log.warn?.("iap pack gift fanout failed", e?.message || e);
      }
    }
    // firstBonus only on a brand-new grant; a same_player redelivery returns the stored (already-bonus) grants without re-flagging.
    return granted(item, { ...rec, firstBonus: rec.outcome === "new" ? bonus.firstBonus : false }, v.expiresAt ?? null);
  }

  async function entitlements(player) {
    if (ageBandOf && blockedByAudience(audience, await ageBandOf(player))) return reply(403, { error: "audience_13plus_only" });
    return reply(200, { entitlements: await repo.listEntitlements(player.id) });
  }

  /** Pub/Sub push: { message: { data: base64(DeveloperNotification), messageId }, subscription }. Auth: ?token= shared secret. */
  async function rtdn(url, b) {
    const got = url.searchParams.get("token") || "";
    const gotBuf = Buffer.from(got, "utf8");
    const expBuf = Buffer.from(rtdnToken, "utf8");
    if (!rtdnToken || gotBuf.length !== expBuf.length || !crypto.timingSafeEqual(gotBuf, expBuf)) return reply(401, { error: "unauthorized" });
    const msg = b?.message;
    if (!msg?.data || !msg?.messageId) return reply(200, { ok: true, ignored: "no_message" });
    let n;
    try { n = JSON.parse(Buffer.from(msg.data, "base64").toString("utf8")); } catch { return reply(200, { ok: true, ignored: "bad_data" }); }
    if (n.packageName && n.packageName !== packageName) return reply(200, { ok: true, ignored: "other_package" });

    const voided = n.voidedPurchaseNotification, one = n.oneTimeProductNotification, sub = n.subscriptionNotification;
    const kind = voided ? "voided" : sub ? "sub_" + sub.notificationType : one ? "one_time_" + one.notificationType : n.testNotification ? "test" : "other";
    const token = voided?.purchaseToken || sub?.purchaseToken || one?.purchaseToken || null;
    // Act first, then log the message id: every action is idempotent, so a Pub/Sub redelivery after a crash is safe.
    let result = { ok: true };
    if (voided && token) {
      // refundType 1 = full refund, 2 = quantity-based partial. Either way the token's grants and entitlements are revoked.
      const r = await repo.revoke("google_play", token, voided.refundType ? "refunded" : "voided");
      let clawback = null;
      if (r.found && onRevoked) clawback = await onRevoked({ playerId: r.playerId, purchaseId: r.purchaseId, grants: r.grants || {} });
      result = { ok: true, revoked: r.found, clawback };
    } else if (sub && (sub.notificationType === 12 || sub.notificationType === 13) && token) {
      // SUBSCRIPTION_REVOKED (12) or SUBSCRIPTION_EXPIRED (13): revoke the subscription entitlement.
      const r = await repo.revoke("google_play", token, sub.notificationType === 12 ? "revoked" : "expired");
      result = { ok: true, revoked: r.found };
    } else if (one && one.notificationType === 2 && token) { // ONE_TIME_PRODUCT_CANCELED: a pending purchase was cancelled
      await repo.cancelPending("google_play", token);
    } // PURCHASED (1) / RENEWED (2): the device re-delivers it and validates; test notifications need nothing.
    const first = await repo.recordEvent(String(msg.messageId), kind, token, n);
    return reply(200, first ? result : { ...result, duplicate: true });
  }

  return { validate, entitlements, rtdn, catalog };
}
