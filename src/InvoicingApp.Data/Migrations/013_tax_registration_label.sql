-- Footer label for a tax's registration number (blank = tax name) and the always-show-on-invoice flag.
ALTER TABLE taxes ADD COLUMN registration_label TEXT NOT NULL DEFAULT '';
ALTER TABLE taxes ADD COLUMN always_show INTEGER NOT NULL DEFAULT 0;
