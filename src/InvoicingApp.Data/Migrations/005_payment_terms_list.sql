-- Business profile payment terms become a user-editable list; first entry is the default for exports.
ALTER TABLE business_profile ADD COLUMN payment_terms_list TEXT NOT NULL DEFAULT 'Due on receipt,Net 15,Net 30,Net 45,Net 60';
ALTER TABLE business_profile DROP COLUMN payment_terms;
