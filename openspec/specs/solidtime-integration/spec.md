# solidtime-integration Specification

## Purpose

Reads unbilled time entries live from the solidtime PostgreSQL database so they can become invoice lines; solidtime itself is never modified.

## Requirements
### Requirement: Configure solidtime connection
The system SHALL store a solidtime PostgreSQL connection (host, port, database, user, password) in application settings and SHALL allow testing it.

#### Scenario: Connection test fails
- **WHEN** the user tests a connection with a wrong password
- **THEN** the system reports the connection error without changing any data

### Requirement: Run configurable extraction query
The system SHALL ship with a default extraction script and SHALL allow the user to edit or replace it in settings. The system SHALL execute the script against the solidtime database and SHALL list the returned entries. The default script SHALL return, per unbilled entry (billable with empty tags): project name, date, quarter-hour-rounded hours, description, time spent, and the entry's billable rate.

#### Scenario: Pull unbilled entries
- **WHEN** the user runs the extraction and the script returns 12 unbilled entries
- **THEN** the app lists all 12 entries for selection

#### Scenario: Query error
- **WHEN** the configured script fails
- **THEN** the error is shown to the user and no entries are added

### Requirement: Selected entries become invoice lines
The system SHALL add user-selected entries as lines on a draft invoice, storing the entry's date in the line's date field, the entry's description in the line's description, the entry's hours as quantity, and the entry's billable rate as default unit price, falling back to the customer's rate when the entry carries none.

#### Scenario: Add entries to draft
- **WHEN** the user selects 3 entries totaling 11.5 hours — two carrying billable rate 85.00, one carrying none — for a customer with rate 90.00
- **THEN** lines totaling quantity 11.5 are added, unit price 85.00 on the rated entries and 90.00 on the unrated one, all editable

#### Scenario: Entry date is stored unformatted
- **WHEN** an entry dated 2026-10-27 becomes a line
- **THEN** the line's date field holds that date and the exported line reads "Oct-27 – <description> (<time spent>)"

### Requirement: Solidtime is read-only
The system SHALL NOT write to the solidtime database; marking entries as invoiced remains a manual action in solidtime.

#### Scenario: No write-back on finalization
- **WHEN** an invoice containing solidtime entries is finalized
- **THEN** no update is made to the solidtime database

### Requirement: Configure solidtime API connection
The system SHALL offer a choice of solidtime connection type — PostgreSQL (direct) or API — in application settings. When API is selected, the system SHALL store an API endpoint URL and an authentication mode: personal API token, or OAuth. Token mode SHALL store the user's API token; OAuth mode SHALL store an OAuth client ID and the signed-in account's tokens. The stored connection type SHALL decide which connector is used when pulling entries, and the connection SHALL be testable in both modes.

#### Scenario: Connection type selects the connector
- **WHEN** the connection type is API and the user pulls solidtime entries
- **THEN** entries are fetched over the solidtime REST API and the PostgreSQL connection is not used

#### Scenario: API connection test fails
- **WHEN** the user tests an API connection with an invalid token
- **THEN** the system reports the API error without changing any data

#### Scenario: API connection test succeeds
- **WHEN** the user tests an API connection with a valid endpoint and credentials
- **THEN** the system reports success

#### Scenario: Organization auto-discovery
- **WHEN** authentication succeeds and the account belongs to one organization
- **THEN** that organization is used without manual entry, and when it belongs to several the user picks from the list

### Requirement: OAuth sign-in and token refresh
In OAuth mode the system SHALL start a solidtime sign-in in the system browser using the authorization-code flow with PKCE and a loopback redirect, SHALL exchange the returned code for access and refresh tokens, and SHALL store them. The system SHALL refresh an expired access token automatically and retry the request once. When a refresh fails (revoked or expired refresh token), the system SHALL report that re-authentication is required and SHALL NOT clear stored settings.

#### Scenario: Sign-in completes
- **WHEN** the user signs in with solidtime and approves access
- **THEN** the tokens are stored, the organizations are discovered, and the connection tests as valid

#### Scenario: Expired access token is refreshed
- **WHEN** a pull request fails because the access token expired and the refresh token is valid
- **THEN** the token is refreshed, the request is retried, and the entries are listed

#### Scenario: Refresh fails
- **WHEN** the refresh token has been revoked
- **THEN** the user is told to sign in again, no entries are added, and the stored settings are left intact

### Requirement: Extract unbilled entries over the solidtime API
When the connection type is API, the system SHALL fetch unbilled entries (billable, not still running, without tags) from the solidtime REST API, resolve each entry's project name and rate, round hours per the customer's rounding options, and list the entries for selection. The system SHALL NOT write to solidtime.

#### Scenario: Pull unbilled entries over the API
- **WHEN** the connection type is API and the organization has 12 unbilled billable entries plus 1 tagged and 1 still-running entry
- **THEN** the app lists the 12 unbilled entries for selection, each with its project name, date, rounded hours, description, and time spent

#### Scenario: Project rate applies with customer fallback
- **WHEN** an API entry belongs to a project with billable rate 85.00 for a customer whose rate is 90.00, and another entry belongs to a project without a rate
- **THEN** the first entry carries rate 85.00 and the second carries 90.00

#### Scenario: API request fails
- **WHEN** the API request fails (bad endpoint, unreachable server, or expired credentials)
- **THEN** the error is shown to the user and no entries are added

#### Scenario: No write-back over the API
- **WHEN** an invoice containing API-sourced solidtime entries is finalized
- **THEN** no write request is made to the solidtime API

### Requirement: Solidtime credentials live in the OS credential store
The system SHALL store solidtime credentials (PostgreSQL password, API personal token, OAuth access/refresh tokens) in the operating system's credential store, keyed per credential, and SHALL NOT store them in the application database. Non-secret connection settings (endpoint, client ID, organization, token expiry) remain in application settings.

#### Scenario: Saving credentials
- **WHEN** the user saves solidtime settings after entering or changing a password, API token, or signing in with OAuth
- **THEN** the credential is written to the OS credential store and the application database keeps no copy

#### Scenario: Loading credentials
- **WHEN** the app reads settings to connect, test a connection, or refresh a token
- **THEN** credentials come from the OS credential store and the connection works as before

#### Scenario: Legacy plaintext is migrated
- **WHEN** the app reads settings whose database still holds a credential in plaintext and the OS store has no entry for it
- **THEN** the value is copied into the OS credential store and cleared from the database

#### Scenario: Credential store failure
- **WHEN** a save cannot write to the OS credential store
- **THEN** the save is refused with an error message and no plaintext copy is written to the database
