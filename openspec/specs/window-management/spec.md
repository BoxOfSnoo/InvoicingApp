# Window Management Specification

## Purpose

Remembers how the user placed the main window (position, size, maximized state) and restores it on launch, while guaranteeing the window never comes back where the user cannot reach it.

## Requirements

### Requirement: Main window placement is restored on launch
The app SHALL remember the main window's position, size, and maximized state from the previous session and SHALL restore them at launch. When there is no remembered state — first run, or the stored state is unreadable — the app SHALL fall back to its default placement (80% of the primary screen's working area).

#### Scenario: Resized and moved window comes back where it was
- **WHEN** the user moves the window to a second monitor, resizes it, closes the app, and launches again with that monitor still connected
- **THEN** the window opens at the remembered position and size on the second monitor

#### Scenario: Maximized window is restored maximized
- **WHEN** the app was closed while maximized and is launched again
- **THEN** the window opens maximized, and un-maximizing returns it to its remembered normal size and position

#### Scenario: First run uses the default placement
- **WHEN** no window state has been saved yet
- **THEN** the window opens at 80% of the primary screen's working area, as before

#### Scenario: Corrupt state file falls back safely
- **WHEN** the stored window state cannot be read or parsed
- **THEN** the app starts normally with the default placement and the invalid file is overwritten on next close

### Requirement: The window is never restored offscreen
Before restoring remembered placement, the app SHALL check the saved window rectangle against the current monitors' working areas. If the rectangle no longer intersects any monitor (monitor unplugged or resolution changed), the app SHALL use the default placement instead.

#### Scenario: Remembered monitor is gone
- **WHEN** the window was last closed on a monitor that is no longer connected and the app is launched
- **THEN** the window opens at the default placement on the primary screen, not at the unreachable remembered position

#### Scenario: Monitor resolution shrank
- **WHEN** the remembered position lies beyond the new bounds of the only monitor
- **THEN** the window opens at the default placement
