# FSToolkit.Next — Recovered Source (v10.0.4)

This source tree was recovered by decompiling `FSToolkit.Core.dll` and `FSToolkit.Next.dll`
(extracted from the single-file exe on your USB) back to compilable C# + XAML, then fixing
the DNS preflight bug. **All of Claude Code's work is preserved**: WPF-UI Fluent theming,
Serilog logging, CLI mode, the new categories (Files & Storage, Security & Audit, Session &
Profiles, System & Network), the Target Overview dashboard, and all 93 action classes / 94 scripts.

## What was fixed (the "DNS: not found" bug)

`src/FSToolkit.App/Services/PreflightService.cs`:
- DNS resolve timeout raised from **1.5s to 5s** — slow corporate DNS on cold
  lookups was timing out, producing false "DNS: not found" on valid assets.
- Added a **2-attempt retry** on DNS resolution (cold corporate DNS often misses the first try).
- Preflight remains advisory and never blocks an action from running.

## Build + deploy

Prerequisites: .NET 8 SDK.

```
build.bat D
```
(replace D with your USB drive letter). This publishes a folder build and copies it to
`<USB>:\FSToolkit\`. Then launch `<USB>:\FSToolkit\FSToolkit.Next.exe`.

### IMPORTANT: PowerShell modules
The PowerShell SDK's built-in modules (Microsoft.PowerShell.Utility etc.) must sit in a
`Modules` folder next to the exe. The folder build includes them automatically. If you ever
see "cannot find the built-in module" again, copy them once:

```powershell
$sdk = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.powershell.sdk" -Directory | Select -First 1 -Expand FullName
Copy-Item -Recurse -Force "$sdk\contentFiles\any\any\runtimes\win\lib\net8.0\Modules" <USB>:\FSToolkit\Modules
```

## NEVER LOSE THE SOURCE AGAIN — put it under git

This source now lives on your hard drive. Keep it there (NOT on the USB). Run once:

```
cd <this folder>
git init
git add .
git commit -m "Recovered v10.0.4 source with DNS fix"
```

The USB is a DEPLOY TARGET ONLY. Source of truth = this git repo on C:.

## Notes on the recovery
- Decompiled code has auto-generated variable names in spots (val, val2, num) — functionally
  identical, just less pretty than hand-written. Comments from the original are gone.
- The XAML was recovered from compiled BAML and is faithful but reformatted.
- 0 compiler errors, 0 warnings.
