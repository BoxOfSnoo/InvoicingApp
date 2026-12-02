# Design

## Context

`ISolidtimeConnector` (Core/Solidtime.cs) is the single seam for solidtime access: `NpgsqlSolidtimeConnector` implements it, `SolidtimePickerViewModel` and `SettingsViewModel` consume it, and tests use `FakeSolidtimeConnector`. Settings persistence is a single `settings` row in the app's SQLite database (`Repositories.cs`); customer rounding needs new columns there too. The solidtime API (docs.solidtime.io/api-reference) authenticates with `Authorization: Bearer <token>`; v1 routes live under `{origin}/api` (verified against `routes/api.php`): `GET {origin}/api/v1/organizations/{orgId}/time-entries?billable=true&active=false&limit&offset` (fields: start, end, duration seconds, description, project_id, tags = tag-ID array) and `GET .../projects` (id, name, billable_rate in cents/hour). Passport OAuth routes live on the origin itself.

## Goals / Non-Goals

**Goals:**
- API connector behind the existing `ISolidtimeConnector` seam so the picker and settings flows need no behavioral redesign.
- Per-customer rounding applied to API-sourced hours.
- Existing PostgreSQL mode keeps working unchanged.

**Non-Goals:**
- Marking entries as invoiced via the API (stays manual in solidtime, per spec).
- Rounding for DB-script mode (the user's SQL already rounds; script is user-owned).
- Pagination UI; task/client endpoints; creating OAuth clients (server-side admin task).

## Decisions

- **Dispatching connector instead of touching every caller.** `SolidtimeSettings` grows a `ConnectionMode` (Database/Api) plus `ApiEndpoint`, auth mode, and API credentials (`ApiToken` for token mode; OAuth client ID + tokens for OAuth mode; `ApiOrganizationId` either way). A thin `SolidtimeConnectorRouter : ISolidtimeConnector` holds both real connectors and forwards `TestConnection`/`RunScript` by mode. `InvoiceListView` and `SolidtimePickerViewModel` keep their exact signatures. Tests keep `FakeSolidtimeConnector` unchanged.
  - Alternative: a factory or mode-based DI registration — more wiring, same result.
- **Two API auth modes: personal token and OAuth.** solidtime runs Laravel Passport; personal tokens work everywhere (hosted included) but OAuth needs a Passport public client (`php artisan passport:client --public`) that only a server admin can create — so token mode stays the zero-setup path and OAuth mode takes a user-supplied client ID.
- **OAuth = authorization-code + PKCE over the system browser.** "Sign in" generates a `code_verifier`/S256 `code_challenge` and `state`, starts an `HttpListener` on a fixed loopback redirect (`http://127.0.0.1:<port>/callback`, the URI registered on the Passport client), and opens `{endpoint}/oauth/authorize?...` in the default browser. The callback delivers the code; the app posts it to `{endpoint}/oauth/token` (`grant_type=authorization_code`, with `code_verifier`, no client secret — public client). Scopes: none requested; Passport grants full access.
- **Token refresh on 401, retried once.** A 401 on any API call triggers `grant_type=refresh_token` at `/oauth/token`; the new access/refresh tokens are persisted, and the original request is retried once. A failed refresh surfaces "re-authentication required" and leaves settings intact (per spec). Expiry is also tracked (`expires_in`) to refresh proactively.
- **Organization auto-discovery.** After first successful auth, `GET {endpoint}/v1/users/me/memberships` lists the account's organizations; one → used automatically, several → user picks. `ApiOrganizationId` remains stored so later pulls need no lookup.
- **`System.Text.Json` + shared static `HttpClient`.** No new dependency; JSON source-gen not needed at this app's scale. `SolidtimeApiConnector` takes an `HttpMessageHandler` in its constructor so unit tests inject a fake handler; no live HTTP in tests.
- **TestConnection (API) = `GET projects`.** One request validates endpoint, token, and organization ID and pre-warms nothing else; non-200 → return the status reason as the error string, same contract as the DB connector (`string?` error).
- **Unbilled filter = API query + client-side tag check.** Query `billable=true&active=false`, page with `limit=500&offset` until a short page; drop entries whose `tags` array is non-empty (same unbilled convention as the SQL script). Hours = rounded duration; `TimeSpent` = `HH:MM` from duration seconds; `TaskDate` = `Mon DD` from start.
- **Rate from projects dictionary.** One `GET projects` call per pull builds `id → (name, billable_rate)`; `BillableRate = cents / 100m`; null when absent → `SolidtimeProjection`'s existing customer-rate fallback applies untouched.
- **Rounding as a pure Core helper.** `SolidtimeRounding.Round(durationSeconds, incrementMinutes, direction)`: Up applies the 5-minute grace (`max(0, ceil((s - 300)/inc))`), Nearest is `round(s/inc)`, none passes through. Defaults on `Customer` (15 min, Up) reproduce the historical quarter-hour ceiling. Stored as two integers on the customer (`rounding_increment` 0/15/30, `rounding_direction` 0=Up/1=Nearest).
- **Schema migration follows the existing pattern.** New nullable-or-default columns added via the repo's established guarded `ALTER TABLE ADD COLUMN` route: `settings` gets `solidtime_connection_type` (default `'db'`), `solidtime_api_endpoint`, `solidtime_auth_mode` (default `'token'`), `solidtime_api_token`, `solidtime_oauth_client_id`, `solidtime_oauth_access_token`, `solidtime_oauth_refresh_token`, `solidtime_oauth_expires_at`, `solidtime_api_organization_id`; `customers` gets `rounding_increment` (default 15), `rounding_direction` (default 0). Existing installs behave identically until the user switches mode.

## Risks / Trade-offs

- [Token stored plaintext in SQLite] → consistent with the existing DB-password storage; app DB is local and user-backed-up. Note in settings UI that credentials are stored locally. (DPAPI/OS keychain would be better; deferred — shortcut: plaintext like the existing DB password, upgrade if the app ever syncs settings off-machine.)
- [Hosted solidtime offers no pre-registered OAuth client for this app] → token mode covers hosted users; OAuth mode is documented as requiring a Passport public client ID from the instance admin.
- [Loopback listener port may be occupied or firewalled] → fixed registered port; on listen failure show a clear error instead of opening the browser.
- [Refresh token revoked or rotated by another sign-in] → surface "re-authentication required"; settings kept, one click to sign in again.
- [API `billable_rate` hidden for tokens lacking permission] → treated as "no rate", customer rate fallback covers it.
- [`limit` max 500 forces paging] → loop until a short page; a very large unbilled backlog just takes more requests.
- [OpenAPI spec lags the live API (repo `openapi.json` omits `billable`)] → verified `TimeEntryResource` PHP source includes `billable`; connector maps defensively (missing field → not billable → skipped).

## Migration Plan

Deploy is a normal app update: schema columns ship with defaults, mode defaults to `db`, nothing changes for current users until they enter API settings. Rollback = previous exe; added columns are ignored by old code.
