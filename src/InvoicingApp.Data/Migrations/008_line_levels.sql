-- Outline levels for invoice lines: 0 = main line, deeper = child of the preceding shallower line.
ALTER TABLE invoice_lines ADD COLUMN level INTEGER NOT NULL DEFAULT 0;
