-- Runs once, on an empty data volume, as the superuser.
--
-- Creates the extensions first, so a missing one fails the first boot here with a clear error.
-- The first EF migration asks for them too, and skips them because they already exist.
-- The app logs in as this same superuser today (D-3). A limited user could not create
-- "vector" itself, so keep this script when the app gets its own user.

CREATE EXTENSION IF NOT EXISTS timescaledb;
CREATE EXTENSION IF NOT EXISTS vector;
