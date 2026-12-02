# Tasks

## 1. Core: state file and geometry check

- [x] 1.1 Add `WindowStateConfig` to Core (Load → `(double X, double Y, double Width, double Height, bool Maximized)?`, Save writes those five fields; missing/corrupt file → null on load, silent skip on save; same JSON style as `DatabaseConfig`) and verify round-trip + corrupt-file tests pass
- [x] 1.2 Add pure `WindowPlacement.IsOnScreen(x, y, width, height, IReadOnlyList<(double Left, double Top, double Width, double Height)> workingAreas)` (intersect-any) and verify unit tests: on-screen passes, unplugged-monitor rect fails, touching-edge counts as visible

## 2. App: restore and save

- [x] 2.1 Wire `WindowStateConfig` at `%APPDATA%\InvoicingApp\window-state.json` through `AppServices`/`App` into `MainWindow`; `OnOpened` loads state, converts each `Screens.All` working area to DIPs (`WorkingArea` / `Scaling`), applies saved bounds + maximized flag via `WindowPlacement.IsOnScreen`, else keeps today's 80% default; verify build is green and existing behavior for no-state launches is unchanged
- [x] 2.2 Save in `OnClosing`: normal state → current position/size + `Maximized=false`; maximized → `Maximized=true` keeping previously stored bounds; verify build green

## 3. Integration checks

- [x] 3.1 `dotnet test` fully green; `openspec validate window-state-persistence --strict` passes
- [x] 3.2 Manual live check: resize/move window → close → relaunch restores it; maximize → close → relaunch opens maximized and un-maximizes to the remembered bounds; change monitor layout (or fake saved offscreen values in the json) → relaunch falls back to 80% of primary
- [x] 3.3 Publish both builds (`-r win-x64`) and smoke-run `builds/Debug/InvoicingApp.exe`
