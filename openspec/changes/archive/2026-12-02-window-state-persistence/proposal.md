# Proposal

## Why

The main window always opens at 80% of the primary screen, centered by the OS. Users who resize or move the window (e.g. onto a second monitor) lose that layout on every launch. Worse, a window restored blindly onto a monitor that no longer exists would be unreachable.

## What Changes

- The main window's position, size, and maximized state are saved when the window closes and restored when the app launches.
- Before restoring, the saved rectangle is checked against the current monitors: if it no longer intersects any screen's working area (monitor unplugged, resolution change), the app falls back to today's behavior — 80% of the primary screen.
- No saved state (first run, unreadable/corrupt file) → same 80% default as today.
- State is stored in a small JSON file in the app's data folder (`%APPDATA%\InvoicingApp`), next to the existing config.json — not in the invoice database.

## Capabilities

### New Capabilities
- `window-management`: the app remembers the main window's placement across launches and never restores it offscreen.

### Modified Capabilities

(none)

## Impact

- `src/InvoicingApp.Core`: small `WindowStateConfig` JSON reader/writer (same pattern as `DatabaseConfig`).
- `src/InvoicingApp/MainWindow.axaml.cs`: restore on open (replacing the unconditional 80% sizing), save on close; `Screens`/`Screen.WorkingArea` used for the offscreen check.
- `src/InvoicingApp/AppServices.cs`: construct the config path (same folder as config.json).
- Tests: config round-trip + offscreen-decision unit tests (pure geometry, no real screens needed).
