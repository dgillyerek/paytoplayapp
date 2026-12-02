// PayToPlay Survival alliance API (Neon Function). DATABASE_URL is injected by Neon; nothing secret lives in git.
import pg from "pg";
import crypto from "node:crypto";
import { attachDatabasePool } from "@neon/functions";
import { worldRoutes, ensurePlaced, WORLD } from "./world.mjs";
import { createIap, googleVerifier, appStoreVerifier, DEFAULT_PACKAGE, AGE_BANDS } from "./iap.mjs";
import { pgIapRepo } from "./iap_repo.mjs";
import { googlePlayClient } from "./googleplay.mjs";
import { appStoreClient } from "./appstore.mjs";
import { createSave } from "./save.mjs";
import { pgSaveRepo } from "./save_repo.mjs";
import { safetyRoutes } from "./safety.mjs";
import { deletionRoutes, deletePlayer } from "./deletion.mjs";
import { audienceMode, blockedByAudience } from "./audience.mjs";
import { moderationRoutes, moderatorAuthorized, moderationReviewPage } from "./moderation.mjs";
import { allianceRoutes, RULES, fanOutPackGifts } from "./alliance.mjs";
import { telemetryRoutes, telemetryModRoutes } from "./telemetry.mjs";

const pool = new pg.Pool({ connectionString: process.env.DATABASE_URL, max: 5 });
pool.on("error", (e) => console.error("pg pool error", e));
attachDatabasePool(pool);
const q = (sql, args = []) => pool.query(sql, args);

export { RULES };
const LIMITS = { signin: [10, 3600], signin_ip: [30, 3600], chat: [20, 60], write: [60, 60], read: [240, 60], telemetry: [60, 60] };

const sha = (s) => crypto.createHash("sha256").update(s).digest("hex");
const json = (body, status = 200) => new Response(JSON.stringify(body), {
  status,
  headers: {
    "content-type": "application/json",
    "access-control-allow-origin": "*",
    "access-control-allow-methods": "GET,POST,PUT,OPTIONS",
    "access-control-allow-headers": "authorization,content-type",
  },
});
const err = (code, status = 400) => json({ error: code }, status);
const clean = (s, max) => (typeof s === "string" ? s.replace(/[\u0000-\u001f\u200b-\u200f\u202a-\u202e\u2060-\u206f\ufeff]/g, "").trim().slice(0, max) : "");

/** Stream-read request body with a hard UTF-8 byte cap so oversized payloads cannot exhaust memory. */
async function readJsonBody(req, maxBytes) {
  const cl = Number(req.headers?.get?.("content-length"));
  if (Number.isFinite(cl) && cl > maxBytes) return { error: ["too_large", 413] };
  let text;
  if (req.body && typeof req.body.getReader === "function") {
    const reader = req.body.getReader();
    const chunks = [];
    let total = 0;
    try {
      while (true) {
        const { done, value } = await reader.read();
        if (done) break;
        total += value.byteLength;
        if (total > maxBytes) {
          await reader.cancel().catch(() => {});
          return { error: ["too_large", 413] };
        }
        chunks.push(value);
      }
    } finally {
      reader.releaseLock();
    }
    text = Buffer.concat(chunks, total).toString("utf8");
  } else {
    text = await req.text();
    if (Buffer.byteLength(text, "utf8") > maxBytes) return { error: ["too_large", 413] };
  }
  if (!text) return { body: {} };
  const parsed = JSON.parse(text);
  if (parsed == null || typeof parsed !== "object" || Array.isArray(parsed)) return { error: ["bad_json", 400] };
  return { body: parsed };
}

function clientIpKey(req) {
  const fwd = req.headers?.get?.("x-forwarded-for") || req.headers?.get?.("x-real-ip") || "";
  const ip = fwd.split(",")[0].trim();
  if (!ip) return null;
  return -Number.parseInt(sha("ip:" + ip).slice(0, 12), 16);
}

// Old rate_hits rows are swept at most once a minute per instance, in the background, not on every request.
let lastSweep = 0;
function sweepRateHits() {
  const now = Date.now();
  if (now - lastSweep < 60_000) return;
  lastSweep = now;
  q("DELETE FROM rate_hits WHERE at < now() - interval '1 day'").catch(() => {});
}
async function limited(playerKey, bucket) {
  const [n, win] = LIMITS[bucket];
  sweepRateHits();
  const { rows } = await q("SELECT count(*)::int c FROM rate_hits WHERE player_id=$1 AND bucket=$2 AND at > now() - make_interval(secs => $3)", [playerKey, bucket, win]);
  if (rows[0].c >= n) return true;
  await q("INSERT INTO rate_hits(player_id,bucket) VALUES($1,$2)", [playerKey, bucket]);
  return false;
}
async function me(req) {
  const a = req.headers.get("authorization") || "";
  if (!a.startsWith("Bearer ")) return null;
  const { rows } = await q("UPDATE players SET last_seen=now() WHERE token_hash=$1 RETURNING id, display_name", [sha(a.slice(7))]);
  return rows[0] || null;
}
const routes = {
  "POST /v1/signin": async (req, b) => {
    const device = clean(b.deviceId, 128);
    if (device.length < 8) return err("bad_device");
    const ipKey = clientIpKey(req);
    if (ipKey != null && await limited(ipKey, "signin_ip")) return err("rate_limited", 429);
    const dh = sha("dev:" + device);
    if (await limited(-Number.parseInt(dh.slice(0, 12), 16), "signin")) return err("rate_limited", 429);
    const token = crypto.randomBytes(32).toString("base64url");
    // New accounts start as age_band='unknown' (restricted), so do not accept arbitrary typed names at signup.
    const name = "Knight" + dh.slice(0, 4);
    const { rows } = await q(`INSERT INTO players(device_hash, token_hash, display_name, castle_x, castle_y) VALUES($1,$2,$3,$4,$5)
      ON CONFLICT (device_hash) DO UPDATE SET token_hash=EXCLUDED.token_hash, last_seen=now() RETURNING id, display_name, power, castle_x, castle_y`,
      [dh, sha(token), name, 0, 0]);
    await ensurePlaced(q, rows[0].id);
    const placed = (await q("SELECT id, display_name, power, castle_x, castle_y, shield_until FROM players WHERE id=$1", [rows[0].id])).rows[0];
    return json({ token, player: placed });
  },
  "POST /v1/profile": async (_r, b, p) => {
    if (await limited(p.id, "write")) return err("rate_limited", 429);
    const name = clean(b.name, 20);
    const ok = (v, max = 1e9) => (Number.isInteger(v) && v >= 0 && v <= max ? v : null);
    // Troops: the client may seed its garrison once (capped); after that the server owns the count and ignores this field.
    const seed = ok(b.troops) == null ? null : Math.min(ok(b.troops), WORLD.seedMax);
    const power = ok(b.power, WORLD.maxPower);
    const heroPower = ok(b.heroPower, WORLD.maxHeroPower);
    await q(`UPDATE players SET display_name=coalesce(nullif($2,''),display_name), power=coalesce($3,power), hero_power=coalesce($5,hero_power),
      troops=CASE WHEN NOT troops_seeded AND $4::int IS NOT NULL THEN $4::int ELSE troops END, troops_at=CASE WHEN NOT troops_seeded AND $4::int IS NOT NULL THEN now() ELSE troops_at END, troops_seeded=troops_seeded OR $4::int IS NOT NULL WHERE id=$1`,
      [p.id, name, power, seed, heroPower]);
    // Stored resources (what PvP raiders can take). Ignore downward stock updates while an enemy attack march is inbound,
    // and subtract unclaimed raid losses so a sync can't undo them.
    if (b.stock && typeof b.stock === "object" && !Array.isArray(b.stock)) {
      const inbound = (await q("SELECT 1 FROM marches WHERE target_player_id=$1 AND kind='attack' AND state='marching' LIMIT 1", [p.id])).rowCount;
      const curStock = inbound ? ((await q("SELECT stock FROM players WHERE id=$1", [p.id])).rows[0]?.stock || {}) : null;
      const pending = (await q("SELECT loot FROM battle_reports WHERE player_id=$1 AND NOT claimed AND kind='defend_lost'", [p.id])).rows;
      const stock = {};
      for (const k of WORLD.lootKinds) {
        const v = ok(b.stock[k]);
        if (v != null) stock[k] = curStock ? Math.max(v, Math.floor(Number(curStock[k]) || 0)) : v;
      }
      for (const r of pending) for (const [k, v] of Object.entries(r.loot || {})) if (v < 0 && k in stock) stock[k] = Math.max(0, stock[k] + v);
      await q("UPDATE players SET stock=$2 WHERE id=$1", [p.id, JSON.stringify(stock)]);
    }
    return json({ ok: true });
  },
};
Object.assign(routes, allianceRoutes({ q, pool, err, json, limited, clean }));
Object.assign(routes, worldRoutes({ q, pool, err, json, limited, clean }));

// Purchases (iap.mjs). Secrets come only from env: GOOGLE_PLAY_SERVICE_ACCOUNT_JSON, IAP_RTDN_PUSH_TOKEN.
const PKG = process.env.GOOGLE_PLAY_PACKAGE_NAME || DEFAULT_PACKAGE;
// Audience switch (audience.mjs): AUDIENCE_MODE=teen_plus (default) | families. Mirrors child_safety.json audience_mode.
const AUDIENCE = audienceMode(process.env);
const saveRepo = pgSaveRepo(pool);
const ageBandOf = async (p) => (await q("SELECT age_band FROM players WHERE id=$1", [p.id])).rows[0]?.age_band ?? "unknown";
const saves = createSave({ repo: saveRepo, ageBandOf, audience: AUDIENCE });
const iap = createIap({
  repo: pgIapRepo(pool),
  verifiers: {
    google_play: googleVerifier(googlePlayClient({ serviceAccountJson: process.env.GOOGLE_PLAY_SERVICE_ACCOUNT_JSON }), PKG),
    app_store: appStoreVerifier(appStoreClient(process.env)),
  },
  packageName: PKG,
  rtdnToken: process.env.IAP_RTDN_PUSH_TOKEN || "",
  onRevoked: (info) => saves.onPurchaseRevoked(info),
  onPackGranted: ({ playerId, purchaseId }) => fanOutPackGifts(q, { playerId, purchaseId }),
  audience: AUDIENCE,
  ageBandOf,
});
const asResponse = (r) => json(r.body, r.status);
Object.assign(routes, {
  "POST /v1/iap/validate": async (_r, b, p) => (await limited(p.id, "write")) ? err("rate_limited", 429) : asResponse(await iap.validate(p, b)),
  "GET /v1/iap/entitlements": async (_r, _b, p) => asResponse(await iap.entitlements(p)),
  // Account age band (COPPA / Play Families). The only age data kept; the client's purchase gate reads it.
  "GET /v1/account": async (_r, _b, p) => json({ id: p.id, ageBand: await ageBandOf(p), cloudSaveConsentAt: await saveRepo.getConsent(p.id), audienceMode: AUDIENCE }),
  "POST /v1/account/age_band": async (_r, b, p) => {
    if (await limited(p.id, "write")) return err("rate_limited", 429);
    if (!AGE_BANDS.includes(b.ageBand)) return err("bad_age_band");
    if (blockedByAudience(AUDIENCE, b.ageBand)) {
      // teen_plus: identified as under 13 (age screen or correction). Delete what was collected by mistake, keep only the
      // under13 marker on the scrubbed row so the block holds (Product checklist A2). The session token stops working.
      await deletePlayer(pool, p.id);
      await q("UPDATE players SET age_band='under13' WHERE id=$1", [p.id]);
      return json({ ok: true, ageBand: "under13", deleted: true });
    }
    await q("UPDATE players SET age_band=$2 WHERE id=$1", [p.id, b.ageBand]);
    return json({ ok: true, ageBand: b.ageBand });
  },
  // Cloud saves (local-first on the client). Blob is game progress only — no PII.
  "GET /v1/save": async (_r, _b, p) => asResponse(await saves.get(p)),
  "PUT /v1/save": async (_r, b, p) => (await limited(p.id, "write")) ? err("rate_limited", 429) : asResponse(await saves.put(p, b)),
});
// Child safety (safety.mjs): chat mode / presets / report / block, restricted names, sticky under13. Wraps routes above.
Object.assign(routes, safetyRoutes({ q, err, json, clean, limited, routes, audience: AUDIENCE }));
// First-party telemetry & crash ingestion (telemetry.mjs, schema 010): 13+ only.
Object.assign(routes, telemetryRoutes({ q, err, json, limited, ageBandOf }));
// In-app account deletion (deletion.mjs): scrubs the player and removes their data (incl. player_saves / save_clawbacks).
Object.assign(routes, deletionRoutes({ pool, err, json, limited }));
// Chat moderation queue (moderation.mjs, schema 008): moderator token, not a player token.
const modRoutes = moderationRoutes({ q, err, json });
Object.assign(modRoutes, telemetryModRoutes({ q, err, json }));
export default {
  async fetch(req) {
    if (req.method === "OPTIONS") return json({});
    const url = new URL(req.url);
    const key = req.method + " " + url.pathname.replace(/\/$/, "");
    if (key === "GET /v1/health") return json({ ok: true, rules: RULES, audienceMode: AUDIENCE });
    if (key === "GET /mod") return moderationReviewPage();
    if (modRoutes[key]) {
      if (!moderatorAuthorized(req, process.env.MODERATION_TOKEN || "")) return err("unauthorized", 401);
      try {
        let mb = {};
        if (req.method === "POST") {
          const parsed = await readJsonBody(req, 4096);
          if (parsed.error) return err(...parsed.error);
          mb = parsed.body;
        }
        return await modRoutes[key](req, mb);
      } catch (e) { console.error(e); return err(e instanceof SyntaxError ? "bad_json" : "server_error", e instanceof SyntaxError ? 400 : 500); }
    }
    const rtdn = key === "POST /v1/iap/rtdn"; // Pub/Sub push: no player token, authenticated by ?token= instead
    const h = rtdn ? null : routes[key]; if (!h && !rtdn) return err("not_found", 404);
    try {
      let body = {};
      const maxBody = key === "PUT /v1/save" ? 220000 : key.startsWith("POST /v1/telemetry/") ? 32768 : key.startsWith("POST /v1/iap/") ? 16384 : 4096; // App Store JWS + Pub/Sub envelopes + telemetry batches are bigger
      if (req.method === "POST" || req.method === "PUT") {
        const parsed = await readJsonBody(req, maxBody);
        if (parsed.error) return err(...parsed.error);
        body = parsed.body;
      }
      if (rtdn) return asResponse(await iap.rtdn(url, body));
      if (key === "POST /v1/signin") return await h(req, body);
      const p = await me(req); if (!p) return err("unauthorized", 401);
      if (req.method === "GET" && await limited(p.id, "read")) return err("rate_limited", 429);
      return await h(req, body, p);
    } catch (e) { console.error(e); return err(e instanceof SyntaxError ? "bad_json" : "server_error", e instanceof SyntaxError ? 400 : 500); }
  },
};
