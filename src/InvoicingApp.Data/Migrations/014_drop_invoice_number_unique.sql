-- Drafts may carry a preset number; two drafts (or a draft and an old
-- invoice) can hold the same provisional value. Uniqueness is enforced at
-- finalization instead, so the partial unique index must go.
DROP INDEX IF EXISTS ix_invoices_number;
