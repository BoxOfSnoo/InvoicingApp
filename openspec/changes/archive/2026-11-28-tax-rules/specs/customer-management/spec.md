# Spec Delta

## MODIFIED Requirements

### Requirement: Per-customer tax treatment
Each customer record SHALL select zero or more taxes from the tax list. Invoice tax totals SHALL apply each selected tax to the invoice subtotal; taxes SHALL NOT compound (no tax on tax).

#### Scenario: Multiple taxes customer invoice totals
- **WHEN** an invoice is created for a customer selecting GST 5% and PST 7%
- **THEN** the invoice shows a GST total of 5% and a PST total of 7% of the subtotal, and the grand total is subtotal plus both

#### Scenario: HST customer invoice totals
- **WHEN** an invoice is created for a customer whose single selected tax is HST 13%
- **THEN** the invoice shows one tax line totaling 13% of the subtotal

#### Scenario: GST+PST customer invoice totals
- **WHEN** an invoice is created for a customer selecting GST 5% and PST 7%
- **THEN** the invoice shows separate GST and PST tax totals

#### Scenario: Customer with no taxes
- **WHEN** an invoice is created for a customer selecting no taxes
- **THEN** the invoice shows no tax lines and the grand total equals the subtotal

## ADDED Requirements

### Requirement: Per-customer payment terms
Each customer record SHALL have payment terms, defaulting to "Due on receipt", with common NET options offered (e.g. Net 15, Net 30, Net 60). Invoice exports SHALL use the invoiced customer's payment terms.

#### Scenario: Payment terms on export
- **WHEN** a finalized invoice is exported for a customer whose payment terms are "Net 30"
- **THEN** the export shows "Net 30" as the payment terms

### Requirement: Per-customer province
Each customer record SHALL have an optional province code. Entering a province SHALL automatically check the taxes whose province list contains that code; the resulting selection SHALL remain manually editable. Blank or absent province SHALL leave the tax selection unchanged.

#### Scenario: Province auto-checks taxes
- **WHEN** the customer's province is set to "BC" and the tax list contains GST with provinces "AB, BC" and PST with provinces "BC"
- **THEN** both taxes are checked, and the user may still uncheck either or check additional taxes

#### Scenario: Province cleared
- **WHEN** the customer's province field is cleared
- **THEN** the tax selection is left unchanged
