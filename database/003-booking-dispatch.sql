BEGIN;

ALTER TABLE bookings ADD COLUMN IF NOT EXISTS dispatched_at timestamptz;

CREATE INDEX IF NOT EXISTS bookings_pending_dispatch_idx ON bookings (created_at, id)
    WHERE status = 'Pending' AND dispatched_at IS NULL;

COMMIT;
