-- Line kinds: normal (priced), note (comment, no amounts), subtotal (running-total display).
ALTER TABLE invoice_lines ADD COLUMN kind TEXT NOT NULL DEFAULT 'normal';
