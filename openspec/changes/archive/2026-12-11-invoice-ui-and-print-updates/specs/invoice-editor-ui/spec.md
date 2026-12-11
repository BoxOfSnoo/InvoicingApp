# Spec Delta

## ADDED Requirements

### Requirement: New invoice bar at the top of the list
The invoice screen SHALL show a full-width shaded rounded-rectangle bar labeled "New Invoice" at the top of the invoice list, above the first list entry, instead of a system-style button. Clicking the bar SHALL start a new invoice draft, equivalent to the former "New Invoice" button.

#### Scenario: Bar starts a draft
- **WHEN** the user clicks the "New Invoice" bar at the top of the invoice list
- **THEN** a new draft invoice is started, exactly as the former "New Invoice" button did

#### Scenario: Bar placement and style
- **WHEN** the invoice screen is displayed
- **THEN** the "New Invoice" bar spans the full width of the invoice list column, is shaded with rounded corners, and sits above the first list entry

### Requirement: Invoice date picker
The invoice screen SHALL offer the invoice date through a date picker control instead of a free-text field, displaying the selected date as YYYY-MM-DD. The picker SHALL default to today for a new draft and SHALL show the stored date when an existing draft is selected.

#### Scenario: New draft defaults to today
- **WHEN** a new invoice draft is started
- **THEN** the date picker shows today's date

#### Scenario: Existing draft shows its stored date
- **WHEN** an existing draft invoice is selected in the list
- **THEN** the date picker shows that draft's stored invoice date

#### Scenario: Saving uses the picked date
- **WHEN** a draft is saved with a date picked from the date picker
- **THEN** the invoice is stored with that date and no date-parse error is possible

### Requirement: Widened customer dropdown
The invoice screen's customer dropdown SHALL be wide enough to display long customer names: its minimum width SHALL be three times the width of the adjacent date field column's default (approximately 700 px), overriding the list-column width that previously capped it.

#### Scenario: Long customer names visible
- **WHEN** the invoice screen displays a customer whose name is longer than the previous dropdown width
- **THEN** the dropdown is approximately 700 px wide so the name is visible without truncation
