# Design

## Context

Sidebar navigation is a list of `NavItem(string Title, object Page, string Icon)` records in `MainWindowViewModel`; icons are hand-drawn 16×16 stroke SVG path strings rendered by `GeometryStringConverter`. Pages are plain views bound via `ContentControl`, resolved through `Microsoft.Extensions.DependencyInjection` in `App.axaml.cs`. No version property exists in either csproj (assembly defaults to 1.0.0).

## Goals / Non-Goals

**Goals:**
- About entry last in the sidebar, matching the existing nav look.
- Page shows app name, version 0.5.0, clickable repo link.

**Non-Goals:**
- No license text, third-party credits, update checks, or telemetry — page shows exactly the three items the spec names.

## Decisions

- **Version source**: add `<Version>0.5.0</Version>` to `InvoicingApp.csproj`; read at runtime via `Assembly.GetEntryAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()`. Single source of truth; a release bump is one csproj line. Alternative (hardcoded string in the ViewModel) rejected: drifts from the shipped binary.
- **Icon**: hand-drawn info-circle path string in `NavItem.Icon` (circle + dot/stem), same stroke style as the other four. No .svg asset file, no new converter — matches every existing nav icon.
- **Link**: `HyperlinkButton` with `NavigateUri` — Avalonia 11+ launches it through the OS launcher automatically. No code-behind needed.
- **ViewModel**: `AboutViewModel` exposes `Version` string only; the view hardcodes the app name and repo URI (static facts, not state).

## Risks / Trade-offs

- [GetEntryAssembly null in odd hosts] → null-coalesce to `"?"`; version read is only for display.
