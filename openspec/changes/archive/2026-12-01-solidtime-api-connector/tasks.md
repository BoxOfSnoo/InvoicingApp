# Tasks

## 1. Core model and rounding

- [x] 1.1 Extend `SolidtimeSettings` with `ConnectionMode` (Database/Api), `ApiEndpoint`, `ApiAuthMode` (Token/OAuth), `ApiToken`, `OAuthClientId`, `OAuthAccessToken`, `OAuthRefreshToken`, `OAuthExpiresAt`, `ApiOrganizationId`; update `SolidtimeDefaults.FromAppSettings` and existing constructor call sites; verify `dotnet test` still compiles green
- [x] 1.2 Add `Customer.RoundingIncrementMinutes` (default 15) and `Customer.RoundingDirection` (Up/Nearest, default Up) to Models.cs; verify build
- [x] 1.3 Implement `SolidtimeRounding.Round(durationSeconds, incrementMinutes, direction)` (Up = `max(0, ceil((s-300)/inc))`, Nearest, none = exact) and unit tests covering 13 min → 0.25 h, 4 min → 0 h, 22 min nearest-15 → 0.25 h, and increment-none passthrough

## 2. Persistence

- [x] 2.1 Add guarded `ALTER TABLE` columns: `settings.solidtime_connection_type` (default 'db'), `solidtime_api_endpoint`, `solidtime_auth_mode` (default 'token'), `solidtime_api_token`, `solidtime_oauth_client_id`, `solidtime_oauth_access_token`, `solidtime_oauth_refresh_token`, `solidtime_oauth_expires_at`, `solidtime_api_organization_id`; `customers.rounding_increment` (default 15), `rounding_direction` (default 0); verify RepositoryTests migration test (old schema → open → new columns present, defaults applied) passes
- [x] 2.2 Read/write the new settings and customer fields in `Repositories.cs`; verify settings round-trip and customer round-trip tests cover the new fields

## 3. API connector

- [x] 3.1 Implement `SolidtimeApiConnector : ISolidtimeConnector` (constructor-injected `HttpMessageHandler`): `TestConnection` = GET projects; `RunScript` = paged `time-entries?billable=true&active=false`, drop entries with non-empty tags, map duration → rounded hours + `HH:MM` time spent, `Mon DD` task date, project name and cents/hour rate from one projects call; verify unit tests with a fake handler cover success paging, tag exclusion, project-rate-with-customer-fallback mapping, and 401/invalid-endpoint errors reported without entries
- [x] 3.2 Add token handling to the API connector: proactive refresh when `OAuthExpiresAt` passed, refresh-on-401 retried once via `POST /oauth/token` (`grant_type=refresh_token`), persist new tokens; failed refresh → "re-authentication required" error, settings kept; verify fake-handler tests cover expired-token refresh, 401→refresh→retry, and revoked refresh token
- [x] 3.3 Add `SolidtimeOAuthService`: PKCE S256 (`code_verifier`/`code_challenge` + `state`), `HttpListener` on fixed loopback `http://127.0.0.1:<port>/callback`, open system browser at `{endpoint}/oauth/authorize`, exchange code at `{endpoint}/oauth/token` (no client secret), store access/refresh/expires_in; organization auto-discovery via `GET /v1/users/me/memberships` (one org → automatic, several → return list for user pick); verify fake-handler tests for code exchange and memberships parsing, plus a listener-error path (port busy → error before opening browser)
- [x] 3.4 Add `SolidtimeConnectorRouter : ISolidtimeConnector` dispatching by `ConnectionMode`; wire Database connector, API connector, and router through DI so picker/settings call sites keep their signatures; verify existing settings and picker tests pass unchanged

## 4. UI

- [x] 4.1 Settings view + view model: connection-type choice (PostgreSQL / API), API endpoint, auth-mode choice; token mode shows masked token field; OAuth mode shows client ID + Sign-in button (browser flow, then organization auto-discovery with a picker when several) and current sign-in state; show DB fields only in Database mode, API fields only in API mode; test-connection and save cover both modes; verify view-model tests round-trip API fields and mode-gated save
- [x] 4.2 Customer view + view model: rounding increment (none/15/30) and direction (up/nearest) fields, defaults 15/up; verify customer view-model tests cover parse errors and defaults
- [x] 4.3 Solidtime pick in API mode rounds hours with the selected customer's options and passes the customer rate as fallback; verify picker tests with rounded durations and existing projection tests stay green

## 5. Integration checks

- [x] 5.1 `dotnet test` fully green; `openspec validate solidtime-api-connector` passes
- [x] 5.2 Manual live check against a real solidtime instance (hosted or self-hosted): token mode — create token, test connection, pull unbilled entries; OAuth mode — create Passport public client, sign in, confirm refresh after token expiry; add to draft, confirm a tagged entry disappears from the next pull
- [x] 5.3 Publish both builds (`dotnet publish src/InvoicingApp -c Debug --self-contained true` and `-c Release`) and smoke-run `builds/Debug/InvoicingApp.exe`
