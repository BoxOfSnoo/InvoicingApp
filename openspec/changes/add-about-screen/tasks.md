# Tasks

## 1. Version

- [x] 1.1 Add `<Version>0.5.0</Version>` to src/InvoicingApp/InvoicingApp.csproj and verify `AboutViewModel` (added next) reports 0.5.0 in a unit test

## 2. About page

- [x] 2.1 Add `AboutViewModel` (Version from assembly informational version) to Core and register it in DI; verify the test from 1.1 passes
- [x] 2.2 Add About NavItem (info-circle icon, last position) to MainWindowViewModel nav list; verify build passes and app shows About at sidebar bottom
- [x] 2.3 Create AboutView (app name, version binding, HyperlinkButton to repo) wired via ContentControl; verify layout renders and link URI is https://github.com/BoxOfSnoo/InvoicingApp

## 3. Verification

- [x] 3.1 Run full test suite; confirm only the 3 known pre-existing failures remain, and dotnet build Debug + publish to builds/Debug succeeds
