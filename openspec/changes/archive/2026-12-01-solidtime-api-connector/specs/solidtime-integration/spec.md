# Spec Delta

## ADDED Requirements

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
