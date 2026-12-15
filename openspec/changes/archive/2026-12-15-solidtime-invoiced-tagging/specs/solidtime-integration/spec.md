# Spec Delta

## MODIFIED Requirements

### Requirement: Run configurable extraction query
The system SHALL ship with a default extraction query and SHALL allow the user to edit or replace it in settings. The query SHALL execute against the solidtime PostgreSQL database and SHALL list the returned entries, each carrying its solidtime entry id. The default query SHALL return, per unbilled entry — billable and not tagged `invoiced` — the entry's solidtime id, project name, date, quarter-hour-rounded hours, description, time spent, and the entry's billable rate.

#### Scenario: Pull unbilled entries
- **WHEN** the user runs the extraction and the query returns 12 unbilled entries
- **THEN** the app lists all 12 entries for selection

#### Scenario: Query error
- **WHEN** the configured query fails
- **THEN** the error is shown to the user and no entries are added

#### Scenario: Only the invoiced tag hides an entry
- **WHEN** one entry is tagged `invoiced` and another carries an unrelated tag
- **THEN** the `invoiced`-tagged entry is not listed and the unrelated-tagged entry is listed

### Requirement: Selected entries become invoice lines
The system SHALL add user-selected entries as lines on a draft invoice, storing the entry's date in the line's date field, the entry's description in the line's description, the entry's hours as quantity, and the entry's billable rate as default unit price, falling back to the customer's rate when the entry carries none. Each line SHALL also carry its source entry's solidtime id.

#### Scenario: Add entries to draft
- **WHEN** the user selects 3 entries totaling 11.5 hours — two carrying billable rate 85.00, one carrying none — for a customer with rate 90.00
- **THEN** lines totaling quantity 11.5 are added, unit price 85.00 on the rated entries and 90.00 on the unrated one, all editable

#### Scenario: Entry date is stored unformatted
- **WHEN** an entry dated 2026-10-27 becomes a line
- **THEN** the line's date field holds that date and the exported line reads "Oct-27 – <description>"

#### Scenario: Line carries its source entry id
- **WHEN** an entry with solidtime id X becomes a line and the draft is saved and reloaded
- **THEN** the line still carries id X

### Requirement: Solidtime is read-only
The system SHALL NOT write to the solidtime PostgreSQL database in any connection mode. In direct (PostgreSQL) mode, marking entries as invoiced remains a manual action in solidtime and no tagging is attempted. In API mode, invoiced state is recorded by tagging entries through the solidtime REST API, per "Tag invoiced entries on finalization".

#### Scenario: No write-back on finalization
- **WHEN** an invoice containing solidtime entries is finalized while the connection type is PostgreSQL (direct)
- **THEN** no write is made to the solidtime PostgreSQL database and no tagging is attempted

### Requirement: Extract unbilled entries over the solidtime API
When the connection type is API, the system SHALL fetch unbilled entries — billable, not still running, and not tagged `invoiced`; entries carrying other tags SHALL be included — from the solidtime REST API, each carrying its solidtime entry id. The system SHALL resolve each entry's project name and rate, round hours per the customer's rounding options, and list the entries for selection. Extraction itself SHALL NOT write to solidtime; invoiced tagging is a separate action per "Tag invoiced entries on finalization".

#### Scenario: Pull unbilled entries over the API
- **WHEN** the connection type is API and the organization has 12 untagged billable entries, 1 entry tagged `invoiced`, 1 entry with an unrelated tag, and 1 still-running entry
- **THEN** the app lists the 13 non-invoiced entries for selection, each with its project name, date, rounded hours, description, and time spent

#### Scenario: Project rate applies with customer fallback
- **WHEN** an API entry belongs to a project with billable rate 85.00 for a customer whose rate is 90.00, and another entry belongs to a project without a rate
- **THEN** the first entry carries rate 85.00 and the second carries 90.00

#### Scenario: API request fails
- **WHEN** the API request fails (bad endpoint, unreachable server, or expired credentials)
- **THEN** the error is shown to the user and no entries are added

#### Scenario: No write-back over the API
- **WHEN** unbilled entries are fetched over the solidtime API
- **THEN** the fetch issues no write requests to solidtime

## ADDED Requirements

### Requirement: Tag invoiced entries on finalization
When an invoice is finalized while the connection type is API and its lines carry solidtime entry ids, the system SHALL tag each mapped entry in solidtime with `invoiced`, the assigned invoice number (e.g. `Invoice00005`), and the invoice year (e.g. `2026`). Tag names SHALL be resolved to solidtime tag ids, and missing tags SHALL be created before tagging. Tagging SHALL preserve any tags the entry already carries.

#### Scenario: Entries are tagged on finalization
- **WHEN** a 3-line API-mode invoice carrying solidtime entry ids is finalized as Invoice00005 in 2026
- **THEN** each of the 3 entries carries the tags `invoiced`, `Invoice00005`, and `2026`, and any tags it already carried are preserved

#### Scenario: Missing tags are created
- **WHEN** the `invoiced` tag does not yet exist in the organization
- **THEN** the system creates it before tagging and the tagging succeeds

#### Scenario: Manual lines are not tagged
- **WHEN** an invoice carries both solidtime-sourced lines and manually added lines
- **THEN** only the entries mapped from solidtime lines are tagged

### Requirement: Finalization is not blocked by tagging
The system SHALL complete invoice finalization locally before tagging solidtime entries. When tagging fails, the invoice SHALL remain finalized, the failure SHALL be reported to the user, and the user SHALL be able to retry tagging for that invoice. Retrying SHALL be idempotent: re-tagging an entry that already carries the tags SHALL NOT change its tags.

#### Scenario: Tagging failure keeps the invoice finalized
- **WHEN** finalization succeeds but solidtime is unreachable while tagging
- **THEN** the invoice remains finalized and the tagging error is reported to the user

#### Scenario: Retry after failure
- **WHEN** the user retries tagging after a failure and solidtime is reachable
- **THEN** the mapped entries are tagged and the error is cleared

#### Scenario: Retry is idempotent
- **WHEN** tagging is retried for an invoice whose entries are already tagged
- **THEN** the entries' tags are unchanged

### Requirement: Reopening does not remove tags
Reopening a finalized invoice to draft SHALL NOT remove tags from solidtime entries; correcting wrongly applied tags remains a manual action in solidtime.

#### Scenario: Tags survive reopening
- **WHEN** a finalized, tagged invoice is reopened
- **THEN** the solidtime entries keep their `invoiced`, invoice-number, and year tags
