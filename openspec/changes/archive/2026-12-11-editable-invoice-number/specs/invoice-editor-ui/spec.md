# Spec Delta

## ADDED Requirements

### Requirement: Draft invoice number field with suggestion
The invoice screen SHALL offer an invoice number field in the draft header area, editable only while the selected invoice is a draft. When the field is empty, it SHALL display the digits finalization would generate next (e.g. 00042, no `Invoice` prefix) as watermark text; entering a value SHALL replace the watermark, and the watermark SHALL never be submitted as the number. A value entered in the field SHALL be left-padded to five digits on save. Finalization SHALL store the field's value prefixed with `Invoice` and left-padded to five digits.

#### Scenario: Watermark suggests the next number
- **WHEN** a draft with no stored number is selected and the settings counter is at 42
- **THEN** the empty number field shows 00042 as watermark text

#### Scenario: Entered digits are padded on save
- **WHEN** the user enters "42" in the number field and saves the draft
- **THEN** the field and the stored draft number show "00042"

#### Scenario: Field disabled on non-drafts
- **WHEN** a finalized or paid invoice is selected
- **THEN** the number field is disabled

#### Scenario: Stored number fills the field
- **WHEN** a draft stored with number "2026-042" is selected
- **THEN** the field shows "2026-042" and no watermark
