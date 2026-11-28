-- v3: user-defined tax list replaces tax treatments.
CREATE TABLE taxes (
    id            INTEGER PRIMARY KEY AUTOINCREMENT,
    name          TEXT NOT NULL,
    rate          TEXT NOT NULL,
    registration  TEXT NOT NULL DEFAULT ''
);

CREATE TABLE customer_taxes (
    customer_id   INTEGER NOT NULL REFERENCES customers (id) ON DELETE CASCADE,
    tax_id        INTEGER NOT NULL REFERENCES taxes (id) ON DELETE CASCADE,
    PRIMARY KEY (customer_id, tax_id)
);

CREATE TABLE invoice_taxes (
    invoice_id    INTEGER NOT NULL REFERENCES invoices (id) ON DELETE CASCADE,
    position      INTEGER NOT NULL,
    name          TEXT NOT NULL,
    rate          TEXT NOT NULL,
    registration  TEXT NOT NULL DEFAULT '',
    PRIMARY KEY (invoice_id, position)
);

ALTER TABLE customers ADD COLUMN payment_terms TEXT NOT NULL DEFAULT 'Due on receipt';

-- Seed taxes from the distinct treatments customers used; carry the profile registrations over.
INSERT INTO taxes (name, rate, registration)
SELECT DISTINCT 'HST', tax_rate1, (SELECT hst_registration FROM business_profile WHERE id = 1)
FROM customers WHERE tax_kind = 'hst';

INSERT INTO taxes (name, rate, registration)
SELECT DISTINCT 'GST', tax_rate1, (SELECT gst_registration FROM business_profile WHERE id = 1)
FROM customers WHERE tax_kind = 'gstpst';

INSERT INTO taxes (name, rate, registration)
SELECT DISTINCT 'PST', tax_rate2, (SELECT pst_registration FROM business_profile WHERE id = 1)
FROM customers WHERE tax_kind = 'gstpst';

-- Re-point customers at the seeded taxes.
INSERT INTO customer_taxes (customer_id, tax_id)
SELECT c.id, t.id
FROM customers c JOIN taxes t
  ON t.name = CASE c.tax_kind WHEN 'hst' THEN 'HST' ELSE 'GST' END
 AND t.rate = c.tax_rate1
WHERE c.tax_kind IN ('hst', 'gstpst');

INSERT INTO customer_taxes (customer_id, tax_id)
SELECT c.id, t.id
FROM customers c JOIN taxes t ON t.name = 'PST' AND t.rate = c.tax_rate2
WHERE c.tax_kind = 'gstpst';

-- Snapshot the taxes of every already-finalized invoice.
INSERT INTO invoice_taxes (invoice_id, position, name, rate, registration)
SELECT i.id, 1, 'HST', i.tax_rate1, (SELECT hst_registration FROM business_profile WHERE id = 1)
FROM invoices i WHERE i.tax_kind = 'hst';

INSERT INTO invoice_taxes (invoice_id, position, name, rate, registration)
SELECT i.id, 1, 'GST', i.tax_rate1, (SELECT gst_registration FROM business_profile WHERE id = 1)
FROM invoices i WHERE i.tax_kind = 'gstpst';

INSERT INTO invoice_taxes (invoice_id, position, name, rate, registration)
SELECT i.id, 2, 'PST', i.tax_rate2, (SELECT pst_registration FROM business_profile WHERE id = 1)
FROM invoices i WHERE i.tax_kind = 'gstpst';

ALTER TABLE customers DROP COLUMN tax_kind;
ALTER TABLE customers DROP COLUMN tax_rate1;
ALTER TABLE customers DROP COLUMN tax_rate2;
ALTER TABLE invoices DROP COLUMN tax_kind;
ALTER TABLE invoices DROP COLUMN tax_rate1;
ALTER TABLE invoices DROP COLUMN tax_rate2;
ALTER TABLE business_profile DROP COLUMN hst_registration;
ALTER TABLE business_profile DROP COLUMN gst_registration;
ALTER TABLE business_profile DROP COLUMN pst_registration;
