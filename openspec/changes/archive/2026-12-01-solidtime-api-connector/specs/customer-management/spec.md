# Spec Delta

## ADDED Requirements

### Requirement: Per-customer time rounding
Each customer record SHALL have time-rounding options: an increment (none, 15 minutes, or 30 minutes) and a direction (up or nearest). The default SHALL be 15 minutes up with a 5-minute grace, matching the app's historical quarter-hour ceiling behavior. The system SHALL apply the selected customer's rounding to tracked time entry hours when they are pulled from the solidtime API for that customer's invoice.

#### Scenario: Default rounding preserves quarter-hour ceiling
- **WHEN** a customer keeps the default options and an API entry lasts 13 minutes
- **THEN** the entry is billed as 0.25 hours, and an entry lasting 4 minutes is billed as 0 hours

#### Scenario: Nearest rounding
- **WHEN** the customer's rounding is 15 minutes nearest and an API entry lasts 22 minutes
- **THEN** the entry is billed as 0.25 hours

#### Scenario: No rounding
- **WHEN** the customer's rounding increment is none and an API entry lasts 13 minutes
- **THEN** the entry is billed as its exact duration
