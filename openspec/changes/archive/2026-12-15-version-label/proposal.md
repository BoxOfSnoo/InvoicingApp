# Proposal

## Why

The version number is only visible on the About page. A small persistent label in the sidebar lets users (and support) see which build is running at a glance, without navigating.

## What Changes

- The main window shows the application version as a small, muted label at the bottom of the navigation sidebar (e.g. `2026.12.1`).
- No other behavior changes; the About page keeps showing the version as before.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities
- `about-screen`: adds a requirement for a persistent version label in the sidebar (the About-page requirements are unchanged).

## Impact

- `src/InvoicingApp.Core/ViewModels/MainWindowViewModel.cs` — expose the version (delegates to the already-injected `AboutViewModel.Version`).
- `src/InvoicingApp/MainWindow.axaml` — sidebar column gets a small label under the nav list.
- No data-layer or test changes; `AboutViewModel.GetVersion` is already tested.
