# Spec Delta

## ADDED Requirements

### Requirement: Modern Accent header shows the business address
The Modern Accent invoice theme SHALL show the business profile's address inside its colored header band, beneath the business name, in addition to the business name and invoice number it already shows.

#### Scenario: Modern Accent header includes address
- **WHEN** an invoice is rendered with the Modern Accent theme
- **THEN** the colored header band displays the business name, the business address beneath it, and the invoice number

#### Scenario: Theme preview matches the export
- **WHEN** the Settings theme preview renders a Modern Accent sample invoice
- **THEN** the preview's header band includes the sample business address, matching the exported PDF
