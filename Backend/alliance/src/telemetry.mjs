// First-party analytics & crash ingestion for 13+ players (Schema: Backend/schema/010_telemetry.sql).
// Hard-enforces the exact event + property allowlist and forbidden-key list from FunnelEvents.cs,
// and refuses under13 (403) or unverified/unknown age (409) accounts server-side.

export const FORBIDDEN_PROPS = new Set([
  "ad_id", "adid", "advertising_id", "advertisingid", "aaid", "idfa", "idfv",
  "device_id", "deviceid", "android_id", "androidid", "imei", "imsi", "mac",
  "email", "name", "display_name", "displayname", "phone", "birth_date", "birthdate",
  "birthday", "user_id", "userid", "player_id", "playerid", "token", "ip", "ip_address",
]);

export const ALLOWED_EVENTS = {
  first_open: new Set(),
  age_gate_shown: new Set(),
  age_gate_completed: new Set(["band"]),
  tutorial_step_start: new Set(["step"]),
  tutorial_step_complete: new Set(["step"]),
  quest_step_complete: new Set(["chain", "quest", "step"]),
  level_up: new Set(["level"]),
  first_battle: new Set(["result"]),
  store_view: new Set(["screen", "source"]),
  iap_attempt: new Set(["sku", "offer", "surface"]),
  iap_success: new Set(["sku", "offer", "surface"]),
  iap_fail: new Set(["sku", "reason", "offer", "surface"]),
  return_d1: new Set(),
  return_d7: new Set(),
  offer_shown: new Set(["offer", "surface", "sku"]),
  offer_tapped: new Set(["offer", "surface", "sku"]),
  runner_result: new Set(["level", "result", "squad_power", "required_power", "power_shortfall", "power_shortfall_pct", "power_ratio"]),
  gem_shortfall: new Set(["surface", "action", "cost", "have", "shortfall"]),
};

const cleanMeta = (v, max) => (typeof v === "string" ? v.replace(/[\u0000-\u001f]/g, "").trim().slice(0, max) : "");
const toClientIso = (ts) => (typeof ts === "number" && Number.isFinite(ts) && ts > 0 && ts < 1e12 ? new Date(ts * 1000).toISOString() : new Date().toISOString());

export function validateEvent(ev) {
  if (!ev || typeof ev !== "object" || Array.isArray(ev)) return { ok: false, error: "bad_event" };
  const name = ev.name;
  if (typeof name !== "string" || !name.trim() || !Object.prototype.hasOwnProperty.call(ALLOWED_EVENTS, name)) {
    return { ok: false, error: "unknown_event" };
  }

  const allowed = ALLOWED_EVENTS[name];
  const props = {};
  if (ev.props !== undefined && ev.props !== null) {
    if (typeof ev.props !== "object" || Array.isArray(ev.props)) return { ok: false, error: "bad_props" };
    for (const [k, v] of Object.entries(ev.props)) {
      if (FORBIDDEN_PROPS.has(k.toLowerCase())) return { ok: false, error: "forbidden_prop:" + k };
      if (!allowed.has(k)) return { ok: false, error: "unexpected_prop:" + k };
      if (v === undefined || v === null) continue;
      if (typeof v !== "string") return { ok: false, error: "bad_prop:" + k };
      if (v.length > 64) return { ok: false, error: "prop_too_long:" + k };
      props[k] = v.replace(/[\u0000-\u001f]/g, "");
    }
  }

  if (name === "age_gate_completed") {
    if (!props.band) return { ok: false, error: "band_required" };
    if (props.band !== "unknown" && props.band !== "under13" && props.band !== "13plus") return { ok: false, error: "bad_band" };
  } else if (name === "offer_shown" || name === "offer_tapped") {
    if (!props.offer) return { ok: false, error: "offer_required" };
    if (!props.surface) return { ok: false, error: "surface_required" };
  } else if (name === "runner_result") {
    if (!props.level) return { ok: false, error: "level_required" };
    if (props.result !== "win" && props.result !== "loss") return { ok: false, error: "bad_result" };
  } else if (name === "gem_shortfall") {
    if (!props.surface) return { ok: false, error: "surface_required" };
    if (!props.action) return { ok: false, error: "action_required" };
  }

  return { ok: true, name, props, ts: toClientIso(ev.ts) };
}

export function telemetryRoutes({ q, err, json, limited, ageBandOf }) {
  async function checkAccess(p) {
    if (await limited(p.id, "telemetry")) return err("rate_limited", 429);
    const band = await ageBandOf(p);
    if (band === "under13") return err("telemetry_under13_blocked", 403);
    if (band !== "13plus") return err("telemetry_age_unknown", 409);
    return null;
  }

  return {
    "POST /v1/telemetry/events": async (_req, b, p) => {
      const deny = await checkAccess(p);
      if (deny) return deny;
      if (!Array.isArray(b.events) || b.events.length === 0 || b.events.length > 50) return err("bad_events_batch");
      const valid = [];
      for (const ev of b.events) {
        const res = validateEvent(ev);
        if (!res.ok) return err(res.error);
        valid.push(res);
      }

      const sessionId = cleanMeta(b.sessionId, 64) || "unknown";
      const appVersion = cleanMeta(b.appVersion, 32);
      const platform = cleanMeta(b.platform, 24);
      const locale = cleanMeta(b.locale, 24);

      const values = [];
      const args = [];
      for (const ev of valid) {
        const i = args.length;
        values.push(`($${i + 1},$${i + 2},$${i + 3},$${i + 4}::jsonb,$${i + 5}::timestamptz,$${i + 6},$${i + 7},$${i + 8})`);
        args.push(p.id, sessionId, ev.name, JSON.stringify(ev.props), ev.ts, appVersion, platform, locale);
      }

      await q(
        `INSERT INTO telemetry_events(player_id, session_id, event_name, props, client_ts, app_version, platform, locale) VALUES ${values.join(",")}`,
        args
      );
      return json({ ok: true, accepted: valid.length });
    },

    "POST /v1/telemetry/crashes": async (_req, b, p) => {
      const deny = await checkAccess(p);
      if (deny) return deny;
      if (!Array.isArray(b.crashes) || b.crashes.length === 0 || b.crashes.length > 10) return err("bad_crashes_batch");
      const rows = [];
      for (const c of b.crashes) {
        if (!c || typeof c !== "object" || Array.isArray(c)) return err("bad_crash");
        const type = cleanMeta(c.type, 128);
        if (!type) return err("crash_type_required");
        rows.push({
          type,
          message: cleanMeta(c.message, 512),
          stack: typeof c.stack === "string" ? c.stack.replace(/[\u0000-\u0008\u000b-\u001f]/g, "").slice(0, 4000) : "",
          ts: toClientIso(c.ts),
        });
      }

      const sessionId = cleanMeta(b.sessionId, 64) || "unknown";
      const appVersion = cleanMeta(b.appVersion, 32);
      const platform = cleanMeta(b.platform, 24);

      const values = [];
      const args = [];
      for (const c of rows) {
        const i = args.length;
        values.push(`($${i + 1},$${i + 2},$${i + 3},$${i + 4},$${i + 5},$${i + 6}::timestamptz,$${i + 7},$${i + 8})`);
        args.push(p.id, sessionId, c.type, c.message, c.stack, c.ts, appVersion, platform);
      }

      await q(
        `INSERT INTO telemetry_crashes(player_id, session_id, error_type, message, stack, client_ts, app_version, platform) VALUES ${values.join(",")}`,
        args
      );
      return json({ ok: true, accepted: rows.length });
    },
  };
}

export function telemetryModRoutes({ q, json }) {
  return {
    "GET /v1/mod/telemetry/summary": async (req) => {
      const rawDays = Number(new URL(req.url).searchParams.get("days"));
      const days = Number.isFinite(rawDays) ? Math.min(90, Math.max(1, Math.trunc(rawDays))) : 7;

      const events = (await q(
        `SELECT event_name, count(*)::int AS count, count(DISTINCT player_id)::int AS players
         FROM telemetry_events WHERE created_at >= now() - make_interval(days => $1)
         GROUP BY event_name ORDER BY count DESC`,
        [days]
      )).rows;

      const offers = (await q(
        `SELECT props->>'surface' AS surface, props->>'offer' AS offer, props->>'sku' AS sku,
                count(*) FILTER (WHERE event_name='offer_shown')::int AS shown,
                count(*) FILTER (WHERE event_name='offer_tapped')::int AS tapped,
                count(*) FILTER (WHERE event_name='iap_attempt')::int AS attempts,
                count(*) FILTER (WHERE event_name='iap_success')::int AS successes
         FROM telemetry_events
         WHERE created_at >= now() - make_interval(days => $1)
           AND event_name IN ('offer_shown','offer_tapped','iap_attempt','iap_success')
         GROUP BY 1, 2, 3 ORDER BY shown DESC, tapped DESC LIMIT 100`,
        [days]
      )).rows;

      const runner = (await q(
        `SELECT props->>'level' AS level,
                count(*) FILTER (WHERE props->>'result'='win')::int AS wins,
                count(*) FILTER (WHERE props->>'result'='loss')::int AS losses,
                round(avg((props->>'power_shortfall')::numeric) FILTER (WHERE props->>'result'='loss' AND props ? 'power_shortfall'), 2) AS avg_loss_shortfall
         FROM telemetry_events
         WHERE created_at >= now() - make_interval(days => $1) AND event_name='runner_result'
         GROUP BY 1 ORDER BY (CASE WHEN (props->>'level') ~ '^\\d+$' THEN (props->>'level')::int ELSE 0 END)`,
        [days]
      )).rows;

      const gemShortfall = (await q(
        `SELECT props->>'surface' AS surface, props->>'action' AS action, count(*)::int AS count,
                round(avg((props->>'shortfall')::numeric) FILTER (WHERE props ? 'shortfall'), 1) AS avg_shortfall
         FROM telemetry_events
         WHERE created_at >= now() - make_interval(days => $1) AND event_name='gem_shortfall'
         GROUP BY 1, 2 ORDER BY count DESC LIMIT 50`,
        [days]
      )).rows;

      const crashes = (await q(
        `SELECT error_type, count(*)::int AS count, count(DISTINCT player_id)::int AS players
         FROM telemetry_crashes WHERE created_at >= now() - make_interval(days => $1)
         GROUP BY error_type ORDER BY count DESC LIMIT 50`,
        [days]
      )).rows;

      return json({ days, events, offers, runner, gemShortfall, crashes });
    },
  };
}
