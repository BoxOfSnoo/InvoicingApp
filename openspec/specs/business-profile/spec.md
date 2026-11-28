# business-profile Specification

## Purpose

Holds the freelancer's business identity that appears on every invoice and controls default payment terms.

## Requirements

### Requirement: Maintain a single business profile
The system SHALL store exactly one business profile containing business name, address, email, phone, and default payment terms, and SHALL allow the user to edit it at any time.

#### Scenario: Edit business profile
- **WHEN** the user changes the business address and saves
- **THEN** the stored profile reflects the new address and subsequent invoices use it

### Requirement: Business profile required for finalization
The system SHALL prevent finalizing or exporting an invoice until the business profile has a business name.

#### Scenario: Finalize with empty business name
- **WHEN** the user attempts to finalize an invoice while the business name is blank
- **THEN** the system blocks finalization and shows a message identifying the missing field

### Requirement: Payment terms options list
The business profile SHALL maintain the list of payment terms options offered on the customer form. The first option SHALL be the default applied when a customer has no terms of its own and the fallback shown on invoice exports.

#### Scenario: Custom options reach the customer form
- **WHEN** the profile's payment terms options are edited to "Cash, Net 10, Net 30" (one per line)
- **THEN** the customer form's payment terms dropdown offers exactly those options, and a customer saved with blank terms gets "Cash"
