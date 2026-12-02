# Design

## Context

`MainWindow.OnOpened` sizes the window to 80% of the primary screen every launch; placement is never persisted. `DatabaseConfig` (Core) already shows the house pattern for launch-time config: a tiny JSON file under `%APPDATA%\InvoicingApp`, `System.Text.Json`, parse failures → defaults. `AppServices` builds that path today. Avalonia exposes monitors via `Window.Screens` (each `Screen.WorkingArea` is a `PixelRect` plus a per-screen `Scaling`).

## Goals / Non-Goals

**Goals:**
- Restore position/size/maximized across launches; never restore onto a monitor that no longer exists.
- Keep the offscreen decision as a pure, unit-testable function (no real screens in tests).

**Non-Goals:**
- Remembering per-customer or per-page window layouts; multi-window support (app has one window).
- Clamping partially-visible windows: a saved rectangle that still intersects a working area restores as-is, even if some edges hang off.

## Decisions

- **Separate JSON file, same folder.** `WindowStateConfig` (Core, mirrors `DatabaseConfig`) reads/writes `%APPDATA%\InvoicingApp\window-state.json` holding `{X, Y, Width, Height, Maximized}` in DIPs. Alternative: extend config.json's anonymous object — rejected because `DatabaseConfig.Save` writes a closed shape and window state is unrelated data; a second small file keeps both classes untouched-shaped.
  - Store DIPs, not pixels: DIPs are what `Window.Position/Width/Height` consume; conversion happens once, against each screen's own `Scaling`.
- **Restore in `OnOpened`, replacing the unconditional 80% sizing.** Screens are only available once the window has a platform handle, so `OnOpened` stays the hook (it already runs today). Flow: load state → pure onscreen check → apply bounds (`WindowStartupPosition.Manual`), else today's 80% default; if `Maximized`, set bounds then `WindowState = Maximized`.
- **Pure geometry helper in Core.** `WindowPlacement.IsOnScreen(x, y, width, height, IReadOnlyList<(double Left, double Top, double Width, double Height)> workingAreas)` = intersect-any test, no Avalonia types, directly unit-tested. The app project only converts `PixelRect / Scaling` to the tuple shape.
- **Saving from `OnClosing`.** When the window is normal: write current position/size, `Maximized=false`. When maximized: write `Maximized=true` and keep the previously stored bounds (maximized `Position/Size` are full-screen values; reusing the stored normal bounds makes un-maximize land back where the user was).
- **Failures are silent defaults.** Missing/corrupt file → default placement; unreadable on save → skip (window still closes). Same posture as `DatabaseConfig`.

## Risks / Trade-offs

- [Scaling change between sessions shifts saved DIPs relative to pixel working areas] → the check runs against current per-screen scaling; a large enough shift fails the intersection and falls back to defaults — the annoying case (unplugged monitor) is exactly the covered one.
- [Brief flicker if the OS shows the window at default before `OnOpened` applies placement] → same hook the app already uses for sizing; acceptable.
- [Window restored "mostly offscreen" but still intersecting] → by design (Non-Goal); the user can still grab the visible part or use Win+arrow.
