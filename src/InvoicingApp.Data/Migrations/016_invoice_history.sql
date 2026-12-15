-- Invoice numbering history: numbers retired when a finalized invoice is reopened.
-- Additive; invoices finalized before this migration simply have no rows.
CREATE TABLE invoice_history (
    id         INTEGER PRIMARY KEY AUTOINCREMENT,
    invoice_id INTEGER NOT NULL REFERENCES invoices (id) ON DELETE CASCADE,
    number     TEXT NOT NULL,
    tags       TEXT NOT NULL DEFAULT '',
    retired_at TEXT NOT NULL
);
