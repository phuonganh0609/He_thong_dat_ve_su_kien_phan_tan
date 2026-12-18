BEGIN;

-- Week 4 acknowledged messages while leaving bookings Pending.
-- Make these bookings eligible for dispatch again during the upgrade.
UPDATE bookings
SET dispatched_at = NULL
WHERE status = 'Pending' AND dispatched_at IS NOT NULL;

COMMIT;
