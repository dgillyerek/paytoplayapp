// 13+ guild chat: profanity filter + moderation queue. Schema: Backend/schema/008_moderation.sql.
// The word list is the theme pack's kids/chat_filter.json, shared with the client (Survival.Domain.Kids.ChatFilter);
// keep the rules here and in ChatFilter.cs in step. The server is authoritative: it masks words, refuses links and
// contact info, and copies every masked / refused message into chat_reports (source='filter') for review.
// Queue: player reports (POST /v1/chat/report) and filter hits land in chat_reports. A moderator reads and resolves them
// over GET /v1/mod/queue and POST /v1/mod/resolve with "Authorization: Bearer <MODERATION_TOKEN>" (env).
// GET /mod is the reviewer page (public HTML; the token is typed in, never shipped).
import crypto from "node:crypto";
import filterJson from "../../../Assets/ThemePack/fantasy_kingdom_a/kids/chat_filter.json" with { type: "json" };

const WORD = /[\p{L}0-9@$]+/gu;
const ZERO_WIDTH = /[\u200b-\u200f\u202a-\u202e\u2060-\u206f\ufeff]/g;
const LINK = /(https?:\/\/|www\.|\b\d{1,3}(?:\.\d{1,3}){3}\b|\b[a-z0-9-]+\.(com|net|org|io|gg|ph|ca|au|nz|me|ly|co|app|xyz|tv|uk|de|fr|ru|dev|ai|info|site|to|cc|us|eu|jp|kr|cn|br|in|es|it|nl|pl)\b)/i;
const EMAIL = /[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}/i;
const PHONE = /(\+?\d[\d\s().-]{7,}\d)/;
const LEET = { 0: "o", 1: "i", 3: "e", 4: "a", 5: "s", 7: "t", "@": "a", $: "s" };

export const fold = (w) => [...w.toLowerCase()].map((c) => LEET[c] ?? c).join("");
export const collapse = (w) => w.replace(/(.)\1+/gu, "$1");

export function createFilter(cfg = filterJson) {
  const words = new Set();
  for (const w of cfg.words || []) { const f = fold(String(w)); if (f) { words.add(f); words.add(collapse(f)); } }
  const blockLinks = cfg.block_links !== false;
  const blockContact = cfg.block_contact_info !== false;
  /** → { text, masked, refusal } ; refusal: 'links_not_allowed' | 'personal_info' | null. */
  return function apply(body) {
    const s = typeof body === "string" ? body.replace(ZERO_WIDTH, "") : "";
    if (blockLinks && LINK.test(s)) return { text: s, masked: 0, refusal: "links_not_allowed" };
    if (blockContact && (EMAIL.test(s) || PHONE.test(s))) return { text: s, masked: 0, refusal: "personal_info" };
    let masked = 0;
    const text = s.replace(WORD, (m) => { const f = fold(m); if (words.has(f) || words.has(collapse(f))) { masked++; return "*".repeat([...m].length); } return m; });
    return { text, masked, refusal: null };
  };
}
export const chatFilter = createFilter();

export const MOD_ACTIONS = ["dismiss", "delete_message", "mute_24h", "mute_7d"];
const MUTE_HOURS = { mute_24h: 24, mute_7d: 168 };

/** Constant-time bearer check; with no MODERATION_TOKEN set the moderation endpoints are off. */
export function moderatorAuthorized(req, token) {
  if (!token || token.length < 24) return false;
  const a = req.headers.get("authorization") || "";
  if (!a.startsWith("Bearer ")) return false;
  const x = Buffer.from(a.slice(7)), y = Buffer.from(token);
  return x.length === y.length && crypto.timingSafeEqual(x, y);
}

/** Routes that take the moderator token instead of a player token (wired in index.mjs before player auth). */
export function moderationRoutes({ q, err, json }) {
  return {
    "GET /v1/mod/queue": async (req) => {
      const status = new URL(req.url).searchParams.get("status") || "open";
      const { rows } = await q(`SELECT id, source, reason, message_id, reported_player_id, reporter_id, body_snapshot, created_at, status, action, reviewed_at
        FROM chat_reports WHERE status=$1 ORDER BY created_at LIMIT 100`, [status === "closed" ? "closed" : "open"]);
      return json({ reports: rows });
    },
    "POST /v1/mod/resolve": async (_req, b) => {
      const id = Number.isSafeInteger(b.id) && b.id > 0 ? b.id : 0;
      const action = MOD_ACTIONS.includes(b.action) ? b.action : null;
      if (!id || !action) return err("bad_request");
      const r = (await q("SELECT id, message_id, reported_player_id, status FROM chat_reports WHERE id=$1", [id])).rows[0];
      if (!r) return err("not_found", 404);
      if (r.status === "closed") return err("already_closed", 409);
      if (action === "delete_message" && r.message_id) await q("DELETE FROM alliance_chat WHERE id=$1", [r.message_id]);
      if (MUTE_HOURS[action] && r.reported_player_id) {
        await q("UPDATE players SET chat_muted_until=greatest(coalesce(chat_muted_until, now()), now() + make_interval(hours => $2)) WHERE id=$1",
          [r.reported_player_id, MUTE_HOURS[action]]);
      }
      await q("UPDATE chat_reports SET status='closed', reviewed=true, action=$2, reviewer_note=$3, reviewed_at=now() WHERE id=$1",
        [id, action, typeof b.note === "string" ? b.note.slice(0, 500) : null]);
      return json({ ok: true, id, action });
    },
  };
}

/** Public reviewer page. Same origin as the function, so the token stays in the browser and is sent only to the queue. */
export function moderationReviewPage() {
  return new Response(`<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Kingdom Defense chat review</title>
<style>
  body { font: 16px/1.4 system-ui, sans-serif; margin: 1.5rem; max-width: 52rem; color: #1c140c; background: #f6f1e6; }
  h1 { font-size: 1.4rem; }
  label { display: block; margin: 0.6rem 0 0.2rem; }
  input, select, button, textarea { font: inherit; }
  input[type=password], input[type=text] { width: 100%; box-sizing: border-box; padding: 0.4rem; }
  article { background: #fff; border: 1px solid #d9c9a8; border-radius: 8px; padding: 0.8rem 1rem; margin: 0.8rem 0; }
  .row { display: flex; gap: 0.4rem; flex-wrap: wrap; margin-top: 0.6rem; }
  button { padding: 0.35rem 0.7rem; }
  .err { color: #8a1f1f; }
  .meta { color: #5c5144; font-size: 0.9rem; }
</style>
</head>
<body>
<h1>Chat review</h1>
<p>Reports and filter hits for Kingdom Defense. The token is the function's MODERATION_TOKEN. It stays in this tab.</p>
<label for="token">Moderator token</label>
<input id="token" type="password" autocomplete="current-password">
<div class="row">
  <button id="open" type="button">Open reports</button>
  <button id="closed" type="button">Closed</button>
</div>
<p id="status" class="err" role="status"></p>
<div id="list"></div>
<script>
const tokenEl = document.getElementById("token");
const statusEl = document.getElementById("status");
const listEl = document.getElementById("list");
const saved = sessionStorage.getItem("modToken");
if (saved) tokenEl.value = saved;
function token() { const t = tokenEl.value.trim(); sessionStorage.setItem("modToken", t); return t; }
async function load(status) {
  statusEl.textContent = "";
  listEl.replaceChildren();
  const t = token();
  if (t.length < 24) { statusEl.textContent = "Token must be at least 24 characters."; return; }
  let res;
  try { res = await fetch("/v1/mod/queue?status=" + status, { headers: { authorization: "Bearer " + t } }); }
  catch (e) { statusEl.textContent = "Could not reach the server."; return; }
  if (!res.ok) { statusEl.textContent = "Queue answered " + res.status + "."; return; }
  const body = await res.json();
  const rows = body.reports || [];
  if (!rows.length) { statusEl.textContent = "No " + status + " reports."; return; }
  for (const r of rows) listEl.appendChild(card(r, status === "open"));
}
function card(r, canResolve) {
  const el = document.createElement("article");
  const meta = document.createElement("p");
  meta.className = "meta";
  meta.textContent = "#" + r.id + " · " + (r.source || "") + " · " + (r.reason || "") + " · player " + (r.reported_player_id ?? "—") + " · " + (r.created_at || "");
  const body = document.createElement("p");
  body.textContent = r.body_snapshot || "";
  el.append(meta, body);
  if (!canResolve) return el;
  const row = document.createElement("div");
  row.className = "row";
  const note = document.createElement("input");
  note.type = "text";
  note.placeholder = "Note (optional)";
  note.maxLength = 500;
  row.appendChild(note);
  for (const action of ["dismiss", "delete_message", "mute_24h", "mute_7d"]) {
    const b = document.createElement("button");
    b.type = "button";
    b.textContent = action;
    b.addEventListener("click", () => resolve(r.id, action, note.value, el));
    row.appendChild(b);
  }
  el.appendChild(row);
  return el;
}
async function resolve(id, action, note, el) {
  statusEl.textContent = "";
  const res = await fetch("/v1/mod/resolve", {
    method: "POST",
    headers: { authorization: "Bearer " + token(), "content-type": "application/json" },
    body: JSON.stringify({ id: id, action: action, note: note })
  });
  if (!res.ok) { statusEl.textContent = "Resolve answered " + res.status + "."; return; }
  el.remove();
}
document.getElementById("open").addEventListener("click", () => load("open"));
document.getElementById("closed").addEventListener("click", () => load("closed"));
</script>
</body>
</html>`, {
    status: 200,
    headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store" },
  });
}
