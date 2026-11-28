-- Tax registration numbers, one per tax.
ALTER TABLE business_profile ADD COLUMN hst_registration TEXT NOT NULL DEFAULT '';
ALTER TABLE business_profile ADD COLUMN gst_registration TEXT NOT NULL DEFAULT '';
ALTER TABLE business_profile ADD COLUMN pst_registration TEXT NOT NULL DEFAULT '';
