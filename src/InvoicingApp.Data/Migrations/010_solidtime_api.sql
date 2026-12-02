-- solidtime API connector settings + per-customer time rounding.
ALTER TABLE settings ADD COLUMN solidtime_connection_type TEXT NOT NULL DEFAULT 'db';
ALTER TABLE settings ADD COLUMN solidtime_api_endpoint TEXT NOT NULL DEFAULT '';
ALTER TABLE settings ADD COLUMN solidtime_auth_mode TEXT NOT NULL DEFAULT 'token';
ALTER TABLE settings ADD COLUMN solidtime_api_token TEXT NOT NULL DEFAULT '';
ALTER TABLE settings ADD COLUMN solidtime_oauth_client_id TEXT NOT NULL DEFAULT '';
ALTER TABLE settings ADD COLUMN solidtime_oauth_access_token TEXT NOT NULL DEFAULT '';
ALTER TABLE settings ADD COLUMN solidtime_oauth_refresh_token TEXT NOT NULL DEFAULT '';
ALTER TABLE settings ADD COLUMN solidtime_oauth_expires_at TEXT;
ALTER TABLE settings ADD COLUMN solidtime_api_organization_id TEXT NOT NULL DEFAULT '';
-- rounding: increment minutes (0 = none), direction 0 = up, 1 = nearest; defaults reproduce the historical quarter-hour ceiling.
ALTER TABLE customers ADD COLUMN rounding_increment INTEGER NOT NULL DEFAULT 15;
ALTER TABLE customers ADD COLUMN rounding_direction INTEGER NOT NULL DEFAULT 0;
