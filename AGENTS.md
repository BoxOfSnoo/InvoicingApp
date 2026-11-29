# AGENTS.md

## Build output

The shippable app is a self-contained single-file exe published to the root-level `builds/` folder:

- `builds/Debug/InvoicingApp.exe`
- `builds/Release/InvoicingApp.exe`

Publish with:

```
dotnet publish src/InvoicingApp -c Debug --self-contained true
dotnet publish src/InvoicingApp -c Release --self-contained true
```

(~60 MB each; all Avalonia/Skia/SQLite natives and QuestPDF fonts are bundled inside the exe.)

Run the app from `builds/<Debug|Release>/InvoicingApp.exe` after changes. Per-project `bin/`/`obj/` output is intermediate build state — do not run binaries from there.

If publish output looks wrong after csproj changes, delete `src/InvoicingApp/obj` first (incremental up-to-date markers are unreliable across config changes). The publish folder should contain only `InvoicingApp.exe` — a csproj target deletes loose native pdbs after publish.
