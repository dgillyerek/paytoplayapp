-- 13+ first-party product telemetry & managed crash ingestion (vendor "first_party").
-- COPPA / Play Families: client hard-gates under-13 and unknown ages, and server endpoints refuse non-13plus accounts.
-- Never stores ad IDs, hardware/device IDs, emails, IPs, or free-text PII; rows cascade and delete on account deletion.

CREATE TABLE IF NOT EXISTS telemetry_events (
  id bigserial PRIMARY KEY,
  player_id bigint NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  session_id text NOT NULL,
  event_name text NOT NULL,
  props jsonb NOT NULL DEFAULT '{}'::jsonb,
  client_ts timestamptz NOT NULL,
  app_version text NOT NULL DEFAULT '',
  platform text NOT NULL DEFAULT '',
  locale text NOT NULL DEFAULT '',
  created_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS telemetry_events_name_created_idx ON telemetry_events(event_name, created_at);
CREATE INDEX IF NOT EXISTS telemetry_events_player_created_idx ON telemetry_events(player_id, created_at);

CREATE TABLE IF NOT EXISTS telemetry_crashes (
  id bigserial PRIMARY KEY,
  player_id bigint NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  session_id text NOT NULL,
  error_type text NOT NULL,
  message text NOT NULL DEFAULT '',
  stack text NOT NULL DEFAULT '',
  client_ts timestamptz NOT NULL,
  app_version text NOT NULL DEFAULT '',
  platform text NOT NULL DEFAULT '',
  created_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS telemetry_crashes_type_created_idx ON telemetry_crashes(error_type, created_at);
CREATE INDEX IF NOT EXISTS telemetry_crashes_player_idx ON telemetry_crashes(player_id);
