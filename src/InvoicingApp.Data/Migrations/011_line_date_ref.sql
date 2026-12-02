-- Line date and reference: date stored yyyy-MM-dd like invoices.invoice_date; ref is free text.
ALTER TABLE invoice_lines ADD COLUMN date TEXT NULL;
ALTER TABLE invoice_lines ADD COLUMN ref TEXT NOT NULL DEFAULT '';
