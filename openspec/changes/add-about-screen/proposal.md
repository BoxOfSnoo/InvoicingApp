# Proposal

## Why

The app has no About screen, so users cannot see which version they are running or find the source repository. A standard "About" entry at the bottom of the sidebar closes that gap with minimal surface area.

## What Changes

- Add an "About" navigation entry at the bottom of the sidebar with a hand-drawn info-circle SVG icon (existing `NavItem` pattern).
- Add an About page displaying the app name, the version number, and a clickable link to the GitHub repository (https://github.com/BoxOfSnoo/InvoicingApp).
- Set the assembly version to 0.5.0 in `InvoicingApp.csproj` (`<Version>`) and display it on the About page via the informational version attribute.

## Capabilities

### New Capabilities
- `about-screen`: Sidebar About entry and the About page content (app name, version, repository link).

### Modified Capabilities

## Impact

- `src/InvoicingApp/InvoicingApp.csproj` (version property)
- `src/InvoicingApp.Core/ViewModels/MainWindowViewModel.cs` (new NavItem)
- New `AboutViewModel` (Core) and `AboutView` (Views), registered in DI
