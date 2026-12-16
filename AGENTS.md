# AGENTS.md

## Build output

The shippable app is a self-contained single-file exe published to the root-level `builds/` folder:

- `builds/Debug/InvoicingApp.exe`
- `builds/Release/InvoicingApp.exe`

Publish with (the csproj no longer pins a RuntimeIdentifier, so pass one per platform):

```
dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64
dotnet publish src/InvoicingApp -c Release --self-contained true -r win-x64
```

(macOS/Linux: `-r osx-x64` / `-r linux-x64`; only cross-compile-checked on a Windows box.)

(~60 MB each; all Avalonia/Skia/SQLite natives and QuestPDF fonts are bundled inside the exe.)

Run the app from `builds/<Debug|Release>/InvoicingApp.exe` after changes. Per-project `bin/`/`obj/` output is intermediate build state — do not run binaries from there.

When the user asks to "build" (or build/run/test the app), they mean publish to the `builds/` folder via the commands above — a plain `dotnet build` alone does not update the runnable exe.

If publish output looks wrong after csproj changes, delete `src/InvoicingApp/obj` first (incremental up-to-date markers are unreliable across config changes). The publish folder should contain only `InvoicingApp.exe` — a csproj target deletes loose native pdbs after publish.

## Versioning

The app version in `src/InvoicingApp/InvoicingApp.csproj` (`<Version>`) uses the format `{YYYY}.{mm}.{increment}` — year, month, and a build counter that increments with each release.

Determine the current date with a system date tool (e.g. `Get-Date` / `date`) before setting the version — never rely on the model's own sense of the date. When bumping, take the current year and month from the system date, reset the third segment to 1 when the month changes, and otherwise increment the third segment by one.
