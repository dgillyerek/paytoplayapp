import test from "node:test";
import assert from "node:assert/strict";
import { validateEvent, telemetryRoutes, telemetryModRoutes, ALLOWED_EVENTS } from "../src/telemetry.mjs";
import { DELETE_STEPS } from "../src/deletion.mjs";

test("validateEvent accepts core and funnel events and rejects PII", () => {
  assert.equal(validateEvent({ name: "first_open" }).ok, true);
  assert.equal(validateEvent({ name: "offer_shown", props: { offer: "offer.gems_m", surface: "gem_shop", sku: "sku.hard_m" } }).ok, true);
  assert.equal(validateEvent({ name: "offer_tapped", props: { offer: "x", surface: "y" } }).ok, true);
  assert.equal(validateEvent({ name: "runner_result", props: { level: "7", result: "loss", squad_power: "0.5", required_power: "1", power_shortfall: "0.5", power_shortfall_pct: "50", power_ratio: "0.5" } }).ok, true);
  assert.equal(validateEvent({ name: "gem_shortfall", props: { surface: "well", action: "toss", cost: "40", have: "10", shortfall: "30" } }).ok, true);
  assert.equal(validateEvent({ name: "offer_shown", props: { surface: "gem_shop" } }).error, "offer_required");
  assert.equal(validateEvent({ name: "runner_result", props: { level: "1", result: "draw" } }).error, "bad_result");
  assert.equal(validateEvent({ name: "level_up", props: { level: "3", email: "a@b.c" } }).error, "forbidden_prop:email");
  assert.equal(validateEvent({ name: "nope" }).error, "unknown_event");
  assert.ok(ALLOWED_EVENTS.offer_shown.has("offer"));
});

const fake = ({ band = "13plus", limited = false } = {}) => {
  const inserts = [];
  const q = async (sql, args) => {
    inserts.push([sql.replace(/\s+/g, " ").trim(), args]);
    if (sql.includes("GROUP BY")) return { rows: [{ event_name: "offer_shown", count: 2, players: 1 }] };
    return { rows: [] };
  };
  const json = (b, s = 200) => ({ status: s, body: b });
  const err = (c, s = 400) => json({ error: c }, s);
  const ageBandOf = async () => band;
  const limitedFn = async () => limited;
  return {
    inserts,
    routes: telemetryRoutes({ q, err, json, limited: limitedFn, ageBandOf }),
    mod: telemetryModRoutes({ q, json }),
  };
};

test("POST /v1/telemetry/events accepts 13plus and blocks under13/unknown/invalid", async () => {
  const ok = fake({ band: "13plus" });
  const body = { sessionId: "s1", events: [{ name: "first_open", ts: 1700000000 }, { name: "offer_shown", props: { offer: "o", surface: "gem_shop" }, ts: 1700000001 }] };
  const accepted = await ok.routes["POST /v1/telemetry/events"]({}, body, { id: 9 });
  assert.equal(accepted.status, 200);
  assert.equal(accepted.body.accepted, 2);
  assert.ok(ok.inserts.some((i) => i[0].startsWith("INSERT INTO telemetry_events")));

  assert.equal((await fake({ band: "under13" }).routes["POST /v1/telemetry/events"]({}, body, { id: 1 })).status, 403);
  assert.equal((await fake({ band: "unknown" }).routes["POST /v1/telemetry/events"]({}, body, { id: 1 })).status, 409);
  assert.equal((await fake().routes["POST /v1/telemetry/events"]({}, { sessionId: "s", events: [] }, { id: 1 })).status, 400);
  assert.equal((await fake().routes["POST /v1/telemetry/events"]({}, { sessionId: "s", events: Array.from({ length: 51 }, () => ({ name: "first_open" })) }, { id: 1 })).status, 400);
  assert.equal((await fake().routes["POST /v1/telemetry/events"]({}, { sessionId: "s", events: [{ name: "bad" }] }, { id: 1 })).status, 400);
  assert.equal((await fake({ limited: true }).routes["POST /v1/telemetry/events"]({}, body, { id: 1 })).status, 429);
});

test("POST /v1/telemetry/crashes accepts 13plus and truncates fields", async () => {
  const ok = fake({ band: "13plus" });
  const long = "x".repeat(5000);
  const r = await ok.routes["POST /v1/telemetry/crashes"]({}, {
    sessionId: "s",
    crashes: [{ type: "System.Exception", message: "boom", stack: long, ts: 1700000000 }],
  }, { id: 3 });
  assert.equal(r.status, 200);
  assert.equal(r.body.accepted, 1);
  const args = ok.inserts.find((i) => i[0].startsWith("INSERT INTO telemetry_crashes"))[1];
  assert.ok(args[4].length <= 4000);
  assert.equal((await fake({ band: "under13" }).routes["POST /v1/telemetry/crashes"]({}, { crashes: [{ type: "E" }] }, { id: 1 })).status, 403);
  assert.equal((await fake({ band: "unknown" }).routes["POST /v1/telemetry/crashes"]({}, { crashes: [{ type: "E" }] }, { id: 1 })).status, 409);
});

test("GET /v1/mod/telemetry/summary returns grouped rows", async () => {
  const { mod } = fake();
  const r = await mod["GET /v1/mod/telemetry/summary"]({ url: "http://x/v1/mod/telemetry/summary?days=3" });
  assert.equal(r.status, 200);
  assert.equal(r.body.days, 3);
  assert.ok(Array.isArray(r.body.events));
});

test("DELETE_STEPS scrub telemetry tables", () => {
  const sql = DELETE_STEPS.map((s) => s[0]).join("\n");
  assert.match(sql, /DELETE FROM telemetry_events/);
  assert.match(sql, /DELETE FROM telemetry_crashes/);
});
