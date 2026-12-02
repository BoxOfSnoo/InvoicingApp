# Proposal

## Why

The app reads unbilled solidtime time entries by opening a read-only connection to solidtime's PostgreSQL database and running a user-supplied SQL script. That requires direct database access, schema knowledge, and breaks when solidtime's schema changes. solidtime now has a public REST API with personal access tokens, which is the supported way to read time entries from both hosted (app.solidtime.io) and self-hosted instances.

## What Changes

- Settings' solidtime connection area gains a connection type choice: **PostgreSQL (direct)** or **API**.
- API mode adds fields: API endpoint URL, auth mode (**personal token** or **OAuth sign-in**), and organization ID. Token mode stores a personal access token; OAuth mode stores a client ID plus access/refresh tokens (authorization-code + PKCE via the system browser, automatic token refresh). The organization is auto-discovered from the account's memberships. The existing host/port/database/user/password/script fields remain for PostgreSQL mode.
- A new solidtime API connector fetches unbilled time entries (`billable=true`, not running, empty tags) via `GET /api/v1/organizations/{org}/time-entries`, resolves project names and per-project billable rates via the projects endpoint, and feeds the existing entry picker. It is read-only, like the DB connector.
- Rounding moves out of the SQL script into the app for API mode: each customer record gains rounding options (increment: none/15/30 minutes; direction: up/nearest). Default (15 up with 5-minute grace) matches today's SQL behavior.
- Rate for API-sourced entries: the project's billable rate, falling back to the customer's hourly rate — mirroring the existing entry-rate-then-customer-rate rule.
- The solidtime picker, projection to invoice lines, and test-connection flow work unchanged for both connector types.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `solidtime-integration`: connection configuration gains an API mode (endpoint, auth mode — personal token or OAuth with refresh — and organization ID) selectable alongside the existing PostgreSQL connection; entry extraction additionally works over the REST API without a SQL script; rounding of entry hours to the customer's configured rounding.
- `customer-management`: each customer gains time-rounding options (increment and direction) applied when converting tracked time entries into invoice lines; default preserves the current quarter-hour-up behavior.

## Impact

- `src/InvoicingApp.Core/Solidtime.cs`: new API connector abstraction alongside `ISolidtimeConnector`; shared rounding logic.
- `src/InvoicingApp.Data`: settings persistence gains API fields (endpoint, auth mode, token or OAuth client ID + tokens, organization ID, connection type); customers table gains rounding columns (SQLite migration for existing databases).
- ViewModels/Views: Settings (connection type + API fields, OAuth sign-in button and organization picker), CustomerList (rounding fields), SolidtimePicker unchanged surface.
- Tests: connector unit tests with a fake HTTP layer; rounding tests; settings/customer round-trip tests.
- No new NuGet dependencies (`HttpClient` + `System.Text.Json`).
