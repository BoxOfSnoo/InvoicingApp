# Design

## Context

`AppServices.Configure()` hardcodes `%APPDATA%\InvoicingApp\invoices.db`, builds one `SqliteDatabase`, and registers all repos/VMs as singletons. `SqliteDatabase` ctor creates the directory and applies migrations transactionally; a corrupt file makes migration throw. Settings already shows the DB path and has a working backup (file copy). All SQLite-specific code lives in `SqliteDatabase` + four `Sqlite*Repository` classes.

## Goals / Non-Goals

**Goals:** choose the database file; remember the choice across launches; safe default (launch-directory `invoices.db`) during dev; reject broken files; minimal UI.

**Non-Goals:** a second database provider (PostgreSQL/MS-SQL/MySQL); cross-provider data migration; runtime hot-swap without restart; multi-database simultaneous access.

## Decisions

- **Last-opened config lives outside any DB**: `%APPDATA%\InvoicingApp\config.json` (`{ "DatabasePath": "..." }`) via a small Core class (`DatabaseConfig.Load/Save`). A pointer stored inside the database would be unreachable before opening one — chicken-and-egg.
- **Default path = `invoices.db` in the launch working directory.** Running from the repo, CWD is the project root, matching "default in the project root for now". Deployed, the database simply sits wherever the exe is launched from. Recorded assumption; changeable by editing `DatabaseConfig.DefaultPath` only.
- **Choosing a file validates before committing**: attempt `new SqliteDatabase(path)` (migrations run). If it throws, show the error and do not save the pointer; the running app keeps its current database. If it succeeds, save the pointer and offer restart.
- **Restart, not hot-swap**: all repos and VMs are singletons holding the open db; rebuilding the DI graph in place risks stale caches. After a successful switch the app relaunches itself (`Process.Start(Environment.ProcessPath)`, then `Shutdown`). One relaunch, zero stale-state risk.
- **Migration groundwork = keep the seam, defer the utility.** Repos are Dapper-over-`DbConnection` behind provider-independent interfaces; a future provider adds parallel repo classes + its own `IDatabase`-equivalent, nothing in Core/UI changes. Cross-provider migration then = dump-all/read-all through the interfaces — implemented when a second provider exists. Today SQLite→SQLite moves are the existing backup (file copy). No speculative `IDatabaseMigration` code now.
- **Settings UI**: keep the existing Database section (path + Backup), add "Open Database…" (save-file picker, any filename) + "Restart Now" confirmation.

## Risks / Trade-offs

- [Restart to switch] → simplest correct option; in-place swap would touch every singleton registration for one feature.
- [Working-directory default] → surprises only if the exe is launched from an unexpected CWD; the Settings page always shows the active path.

## Migration Plan

Additive: config class, `AppServices` path resolution, Settings additions. Existing `%APPDATA%` databases keep working by choosing them once via "Open Database…". Rollback = revert to hardcoded path.
