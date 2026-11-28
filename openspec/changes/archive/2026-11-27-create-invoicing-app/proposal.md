# Proposal

## Why

As a freelance developer I bill multiple customers from tracked work (solidtime) and ad-hoc job spreadsheets, with no single tool that turns that work into a professional invoice with correct Canadian tax treatment (GST+PST vs HST per customer). A purpose-built desktop app removes manual invoice assembly and rate lookups.

## What Changes

- New AvaloniaUI (C#, .NET, MVVM) desktop application, created from scratch — no existing code.
- Single-user local app storing data in SQLite, behind a switchable database-adapter interface (SQLite implemented in v1; Postgres/MS-SQL/MySQL adapters can be added later without touching view models).
- Manage freelancer business profile, customers with billing details, per-customer rates, and per-customer tax profile (GST+PST or HST).
- Create invoices with detail lines; lines sourced manually, from imported spreadsheets (job information), or from unbilled solidtime time entries read live from its PostgreSQL database via a user-supplied extraction query.
- Invoice display on screen; export to PDF (QuestPDF) and Excel.
- Testable MVVM: view models hold no data-access or rendering dependencies.

## Capabilities

### New Capabilities

- `business-profile`: freelancer's business identity (name, address, contact, payment terms) used on invoices.
- `customer-management`: customer records — billing details, per-customer rates, and tax treatment (GST+PST or HST).
- `invoice-management`: invoice lifecycle — creation, line editing, numbering, amounts/tax totals, status (draft/finalized/paid), persisted in the app database.
- `invoice-import`: import job information from a spreadsheet (Excel/CSV) into detail lines of an invoice.
- `solidtime-integration`: live read of unbilled time entries from solidtime's PostgreSQL database for use as invoice lines; invoiced-tagging stays manual in solidtime.
- `invoice-export`: render an invoice on screen and export to PDF (QuestPDF) and Excel.
- `data-storage`: application data persisted through a provider-switchable database adapter layer; SQLite provider in v1.

### Modified Capabilities

(none — no existing specs)

## Impact

- New .NET solution and projects under `D:\Projects\InvoicingApp` (src/ and tests/): Avalonia UI project, Core (domain + view models), Data (adapters), Tests.
- New dependencies: Avalonia, CommunityToolkit.Mvvm, QuestPDF (Community license — revenue under threshold, no watermark), ClosedXML, Microsoft.Data.Sqlite; Npgsql for the solidtime read-only connection.
- External systems: solidtime PostgreSQL database (read-only, user-supplied SQL extraction script).
- No existing code or APIs affected — greenfield.
