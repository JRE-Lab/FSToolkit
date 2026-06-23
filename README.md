# FSToolkit.Next

[![build](https://github.com/JRE-Lab/FSToolkit.Next/actions/workflows/build.yml/badge.svg)](https://github.com/JRE-Lab/FSToolkit.Next/actions/workflows/build.yml)

**A modern remote Windows administration toolkit for IT teams — by James Elliott.**

A .NET 8 WPF desktop app that gives a help‑desk / desktop‑support technician a single,
graph‑driven console for diagnosing and fixing Windows workstations across a network. It
wraps **95 PowerShell actions** in 6 categories behind a point‑and‑click UI, runs them locally
or against remote targets over WinRM, and writes a tamper‑evident audit log of everything it does.

It's a ground‑up refresh of a 15‑year‑old in‑house "FS Maintenance Toolkit," rebuilt as a
testable, portable, source‑controlled application.

> ⚠️ **Authorized use only.** This is an active remote‑administration tool (it can read LAPS
> passwords, clear credentials, reboot machines, deploy software, and scan subnets). Use it only
> on systems and networks you own or are explicitly authorized to manage. See
> [Security & authorization](#security--authorization).

---

## Highlights

- **Graph view** — a live, machine‑centred node map (the target, its peripherals, sessions,
  software, listening ports, scheduled tasks, certs, hardware). Health‑coloured nodes, drill‑down
  sub‑graphs, snapshot + diff, PNG/JSON export, and a monitoring mode that auto‑refreshes every
  30s and pulses on change. Any of the 95 actions can be launched directly from a node.
- **95 actions, 6 categories** — Diagnostics, Tech Menu, Printer Options, Common Software Fixes,
  Computer Maintenance, and Processes & Services. Full list in
  [`SCRIPT-REFERENCE.md`](SCRIPT-REFERENCE.md).
- **Local or remote** — every action works against `.`/`localhost` or a remote host over WinRM,
  with a loopback‑safe execution path so the local machine is a valid target everywhere.
- **Multi‑method subnet discovery** — finds ping‑silent devices (printers, firewalled PCs,
  medical/IoT gear) via ping **+** TCP probes **+** the ARP table, and resolves host names.
- **Portable** — runs from a USB stick; DNS suffix is auto‑detected from the host PC with a
  saved per‑site override, so it works at any site without knowing the domain in advance.
- **Tamper‑evident audit log** — every run is recorded to a local SQLite `audit.db` with a hash
  chain; password‑kind parameters are redacted at write time. A diagnostic bundle is one click.
- **CLI mode** — the same actions are scriptable from the command line for automation.

## Requirements

- **Windows 10 / 11** (x64).
- **Run as administrator** — most actions need elevation; the app warns on startup if it isn't elevated.
- **WinRM / PowerShell remoting** enabled on remote targets (there's a "Enable PowerShell remoting" action to help bootstrap).
- Admin share (`\\<target>\C$`) reachable for the file‑copy / deploy actions.
- To build from source: **.NET 8 SDK**.

## Quick start (USB / prebuilt)

1. Copy the published `FSToolkit` folder to a USB stick (see [build](#build-from-source)).
2. Right‑click **`FSToolkit.Next.exe`** → **Run as administrator**.
3. Type a computer name (or `.` for the local machine) and press **Enter** to run preflight and
   load the overview.
4. Open the **Graph view** to explore the machine and launch actions from nodes.

## Build from source

```powershell
# one-shot: build, publish self-contained, and deploy to a USB drive (D: by default)
build.bat D
```

Or with the .NET CLI directly:

```powershell
dotnet restore FSToolkit.Next.sln
dotnet build   FSToolkit.Next.sln -c Release
# self-contained publish (what build.bat does):
dotnet publish src\FSToolkit.App\FSToolkit.App.csproj -c Release -r win-x64 --self-contained true
```

> **PowerShell modules:** the app hosts PowerShell in‑process, so the PowerShell SDK's built‑in
> modules must sit in a `Modules\` folder next to the exe. `build.bat` bundles them automatically;
> see [`RECOVERY-NOTES.md`](RECOVERY-NOTES.md) if you ever see a "cannot find the built‑in module" error.

## Architecture

```
src/
  FSToolkit.Core/        logic only, no UI — testable in isolation
    ActionOrchestrator        routes an action to local or remote execution
    PowerShell/               in-process PowerShell host (+ loopback shim for remote -Session)
    Actions/                  IAction, ScriptAction, ActionRegistry, ActionParameter
    Actions.Implementations.* one class per action, grouped by category
    Audit/                    hash-chained SQLite audit log + redaction
  FSToolkit.App/         WPF UI (MVVM via CommunityToolkit.Mvvm, WPF-UI Fluent theme, Serilog)
    Views/GraphWindow         the graph console
    ViewModels/ Services/     MainViewModel, Preflight, TargetOverview, GraphData, UserSettings
scripts/                 the 95 .ps1 actions, by category (copied next to the exe at build)
```

The **Core/App split is deliberate**: all logic lives in `FSToolkit.Core` with zero WPF
dependencies so it can be exercised without a UI. The app was rebuilt from a decompile after a
total source loss — see [`RECOVERY-NOTES.md`](RECOVERY-NOTES.md).

## Security & authorization

This tool performs **active operations on live networks**. Some specifics worth calling out:

- **Subnet scan** does a light TCP touch on common ports across the whole /24 — that is more
  visible to security monitoring than a ping sweep. Keep it **opt‑in and authorized**; the UI warns
  before running it on a managed network.
- Actions like **Reveal LAPS password**, **Clear Windows credentials**, **Auto‑login breaker**,
  **Restart workstation**, and **Deploy software** are powerful and audited.
- Every run is written to the hash‑chained audit log. Password‑kind parameters are redacted at
  audit‑write time, and the exported diagnostic bundle is safe to share.

**Get written authorization before using this at any site.** It is built for IT staff operating
on networks they are employed/contracted to administer.

## Documentation

- [`SCRIPT-REFERENCE.md`](SCRIPT-REFERENCE.md) — all 95 actions, by category, with descriptions.
- [`CHANGELOG.md`](CHANGELOG.md) — version history (current: v10.6.5).
- [`RECOVERY-NOTES.md`](RECOVERY-NOTES.md) — how the source was recovered and how to build/deploy.
- [`CONTRIBUTING.md`](CONTRIBUTING.md) — how to add an action and the verify‑before‑ship workflow.

## License

Copyright © 2026 James Elliott. **All rights reserved** — see [`LICENSE`](LICENSE). Source is
public for reference; it is not open source and may not be reused or redistributed without
permission.
