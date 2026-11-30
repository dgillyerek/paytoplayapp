-- Performance indexes, uniqueness constraints, and cleanup for hot runtime queries & account deletion.
-- Idempotent: safe to run on existing Neon databases.

-- Hot runtime queries (eliminate full table scans)
CREATE INDEX IF NOT EXISTS rate_hits_at_idx ON rate_hits(at);
CREATE INDEX IF NOT EXISTS help_given_helper_created_idx ON help_given(helper_id, created_at);
CREATE INDEX IF NOT EXISTS world_nodes_respawn_at_idx ON world_nodes(respawn_at) WHERE respawn_at IS NOT NULL;
CREATE INDEX IF NOT EXISTS marches_live_due_idx ON marches (
  (CASE state WHEN 'marching' THEN arrive_at WHEN 'gathering' THEN gather_until ELSE return_at END),
  id
) WHERE state <> 'done';

-- Prevent duplicate open help requests per (player, task) & duplicate help_thanks gifts per (source, recipient)
CREATE UNIQUE INDEX IF NOT EXISTS help_requests_open_player_task_uidx ON help_requests(player_id, task_key) WHERE open;
CREATE INDEX IF NOT EXISTS help_requests_player_created_idx ON help_requests(player_id, created_at);
CREATE UNIQUE INDEX IF NOT EXISTS alliance_gifts_source_recipient_uidx ON alliance_gifts(source, recipient_id);

-- Foreign-key / secondary lookups hit by settlement, refunds, reports, and account deletion
CREATE INDEX IF NOT EXISTS alliances_leader_id_idx ON alliances(leader_id);
CREATE INDEX IF NOT EXISTS alliance_chat_player_id_idx ON alliance_chat(player_id);
CREATE INDEX IF NOT EXISTS world_nodes_occupier_march_idx ON world_nodes(occupier_march_id) WHERE occupier_march_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS marches_target_player_idx ON marches(target_player_id) WHERE target_player_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS battle_reports_player_unclaimed_idx ON battle_reports(player_id) WHERE NOT claimed;
CREATE INDEX IF NOT EXISTS battle_reports_march_id_idx ON battle_reports(march_id) WHERE march_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS battle_reports_opponent_id_idx ON battle_reports(opponent_id) WHERE opponent_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS player_entitlements_purchase_id_idx ON player_entitlements(purchase_id) WHERE purchase_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS iap_rtdn_events_token_idx ON iap_rtdn_events(purchase_token) WHERE purchase_token IS NOT NULL;
CREATE INDEX IF NOT EXISTS chat_reports_reporter_id_idx ON chat_reports(reporter_id) WHERE reporter_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS chat_reports_reported_player_id_idx ON chat_reports(reported_player_id) WHERE reported_player_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS chat_blocks_blocked_id_idx ON chat_blocks(blocked_id);

-- Drop redundant index (UNIQUE (x, y) on world_nodes already provides an identical unique B-tree index)
DROP INDEX IF EXISTS world_nodes_xy_idx;
