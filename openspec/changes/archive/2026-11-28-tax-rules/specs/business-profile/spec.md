# Spec Delta

## ADDED Requirements

### Requirement: Payment terms options list
The business profile SHALL maintain the list of payment terms options offered on the customer form. The first option SHALL be the default applied when a customer has no terms of its own and the fallback shown on invoice exports.

#### Scenario: Custom options reach the customer form
- **WHEN** the profile's payment terms options are edited to "Cash, Net 10, Net 30" (one per line)
- **THEN** the customer form's payment terms dropdown offers exactly those options, and a customer saved with blank terms gets "Cash"

## REMOVED Requirements

### Requirement: Tax registration numbers
**Reason**: Registration numbers move onto individual taxes (tax-management), so the profile no longer stores HST/GST/PST registration fields; invoices print each applied tax's snapshotted registration number.
**Migration**: The startup migration copies existing profile registration numbers onto the seeded tax rows; the Business Profile tab drops the three registration fields.
