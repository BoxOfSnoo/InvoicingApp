-- solidtime entry id: nullable link from an imported invoice line back to its solidtime
-- time entry, used to tag entries after finalization. Additive; existing lines keep NULL.
ALTER TABLE invoice_lines ADD COLUMN solidtime_entry_id TEXT NULL;