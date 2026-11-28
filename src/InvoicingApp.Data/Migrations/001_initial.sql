-- v1 schema
CREATE TABLE business_profile (
    id            INTEGER PRIMARY KEY CHECK (id = 1),
    name          TEXT NOT NULL DEFAULT '',
    address       TEXT NOT NULL DEFAULT '',
    email         TEXT NOT NULL DEFAULT '',
    phone         TEXT NOT NULL DEFAULT '',
    payment_terms TEXT NOT NULL DEFAULT ''
);
INSERT INTO business_profile (id) VALUES (1);

CREATE TABLE customers (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    name        TEXT NOT NULL,
    address     TEXT NOT NULL DEFAULT '',
    email       TEXT NOT NULL DEFAULT '',
    hourly_rate TEXT NOT NULL DEFAULT '0',
    tax_kind    TEXT NOT NULL DEFAULT 'hst' CHECK (tax_kind IN ('hst', 'gstpst')),
    tax_rate1   TEXT NOT NULL DEFAULT '0',
    tax_rate2   TEXT NOT NULL DEFAULT '0',
    is_active   INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE invoices (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    customer_id  INTEGER NOT NULL REFERENCES customers (id),
    invoice_date TEXT NOT NULL,
    notes        TEXT NOT NULL DEFAULT '',
    status       TEXT NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'finalized', 'paid')),
    number       TEXT,
    payment_date TEXT,
    tax_kind     TEXT,
    tax_rate1    TEXT,
    tax_rate2    TEXT
);
CREATE UNIQUE INDEX ix_invoices_number ON invoices (number) WHERE number IS NOT NULL;

CREATE TABLE invoice_lines (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    invoice_id  INTEGER NOT NULL REFERENCES invoices (id) ON DELETE CASCADE,
    description TEXT NOT NULL,
    quantity    TEXT NOT NULL,
    unit_price  TEXT NOT NULL
);

CREATE TABLE settings (
    id                   INTEGER PRIMARY KEY CHECK (id = 1),
    next_invoice_number  INTEGER NOT NULL DEFAULT 1,
    solidtime_host       TEXT NOT NULL DEFAULT '',
    solidtime_port       INTEGER NOT NULL DEFAULT 5432,
    solidtime_database   TEXT NOT NULL DEFAULT '',
    solidtime_user       TEXT NOT NULL DEFAULT '',
    solidtime_password   TEXT NOT NULL DEFAULT '',
    solidtime_script     TEXT NOT NULL DEFAULT ''
);
INSERT INTO settings (id) VALUES (1);
