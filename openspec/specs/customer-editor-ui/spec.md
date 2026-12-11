# customer-editor-ui Specification

## Purpose

Defines how the customer screen is operated: list layout and how a new customer is started, mirroring `invoice-editor-ui` for the customer page.

## Requirements

### Requirement: New customer bar at the top of the list
The customer screen SHALL show a full-width shaded rounded-rectangle bar labeled "New Customer" at the top of the customer list, above the first list entry, instead of a system-style button elsewhere on the screen. Clicking the bar SHALL start a new customer (activate the new-customer draft in the editor).

#### Scenario: Bar starts a new customer
- **WHEN** the user clicks the "New Customer" bar at the top of the customer list
- **THEN** the editor is cleared for a new customer draft, exactly as the former "New Customer" button did

#### Scenario: Bar placement and style
- **WHEN** the customer screen is displayed
- **THEN** the "New Customer" bar spans the full width of the customer list column, is shaded with rounded corners, sits above the first list entry, and no separate system-style "New Customer" button appears elsewhere on the screen
