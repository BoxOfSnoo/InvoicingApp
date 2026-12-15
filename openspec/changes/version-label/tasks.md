# Tasks

## 1. Implementation

- [x] 1.1 Expose the version on `MainWindowViewModel` (delegate to the injected `AboutViewModel.Version`); verify the project compiles (`dotnet build src/InvoicingApp`).
- [x] 1.2 Add a small muted version label at the bottom of the sidebar in `MainWindow.axaml`; verify it renders under the nav list.
- [ ] 1.3 Run the app and verify the sidebar shows the version (e.g. `2026.12.1`) at the bottom on every page.
- [x] 1.4 Extend the sidebar container to full window height with the version pinned to its bottom and a flexible spacer between nav list and label; verify the project compiles and the layout renders.
