# Spec Delta

## Purpose

Holds the freelancer's business identity that appears on every invoice and controls default payment terms.

## ADDED Requirements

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

### Requirement: Tax registration numbers
The system SHALL store optional HST, GST, and PST registration numbers in the business profile and SHALL print the applicable ones on finalized invoice exports (HST number for HST customers, GST and PST numbers for GST+PST customers).

#### Scenario: Export with registrations
- **WHEN** a finalized invoice is exported and the profile has the matching registration numbers
- **THEN** the export shows them next to the total
