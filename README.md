# FSToolkit.Next

A Windows desktop app that helps IT support staff find and fix problems on Windows PCs, on their own machine or over the network.

![Graph view showing a sample PC, its printers, services, disks and connections](docs/images/graph-view.png)

*The real app running with `--sample`. The computer, names and addresses are made up.*

## Why it matters

Support technicians often jump between a dozen tools to answer one question about a PC. FSToolkit gathers the PC's state in one picture, marks what looks wrong, and offers the matching fix next to it. Each action is written to an audit log.

## What it does

- **Graph view.** Shows a PC with its printers, services, disks, connections, updates and certificates. Problems are marked in orange or red.
- **94 actions.** PowerShell scripts for diagnostics, printers, software fixes, maintenance and processes. See the [full list](SCRIPT-REFERENCE.md).
- **Local or remote.** Runs on this PC or on others through PowerShell remoting (WinRM).
- **Audit log.** Saves each action to a local SQLite file. Entries are hash-chained so later edits can be detected, and password fields are redacted before saving.
- **Command line.** The same actions can run from scripts.

## Try it safely

You need Windows 10 or 11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download) or newer.

```powershell
git clone https://github.com/JRE-Lab/FSToolkit.git
cd FSToolkit
dotnet build FSToolkit.Next.sln -c Release
.\src\FSToolkit.App\bin\Release\net8.0-windows\FSToolkit.Next.exe --sample
```

Sample mode uses made-up data. It does not read your PC or network, and its actions are turned off.

To list every action without running one, add `--list` in place of `--sample`.

## Real use

Run the app as administrator and enter a computer name, or `.` for your own PC. Remote PCs need PowerShell remoting turned on. `build.bat D` builds a portable copy on USB drive `D:`.

Many actions change or remove things. Some can read local admin passwords, clear saved credentials, restart PCs or scan a network. Use them only on systems you own or have written permission to manage.

## How it works

| Folder | Contents |
|---|---|
| `src/FSToolkit.Core` | Action list, PowerShell runner and audit log, with no user interface code |
| `src/FSToolkit.App` | WPF desktop app and command line |
| `scripts` | The PowerShell script behind each action |

## Status

Version 10.6.6, a working tool.

- The solution builds with 0 errors. It still has 248 compiler warnings, mostly from generated-looking code: the C# source was rebuilt from a compiled copy after the original was lost.
- 189 automated checks confirm that every script parses and takes the expected parameters. They do not run the actions.
- Some software fixes are for specific products and have paths you must adjust. The script headers say which.

Run the checks with [Pester](https://pester.dev) 5:

```powershell
Invoke-Pester scripts/tests
```

Designed, directed and tested by James Elliott, built with AI coding tools.

## License

Copyright 2026 James Elliott. All rights reserved. You may read the source, but it is not open source. See [LICENSE](LICENSE).
