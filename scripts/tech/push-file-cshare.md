WHEN TO USE
  Copying a driver, installer, script, or troubleshooting tool to a user's workstation
  before telling them to run it. Works when WinRM is broken as long as you can reach \\target\c$.

WHAT IT DOES
  Copies SourcePath from your admin workstation to \\<target>\c$\<DestinationPath> over SMB.
  SHA-256 hashes both endpoints; the Verified field tells you whether they match.

WHAT IT DOES NOT DO
  Does not execute the file after copying. Follow with process.restart-service, a manual
  RunOnce registry value, or a scheduled task to actually run it.

GOTCHAS
  Requires SMB access (TCP 445) to the admin share, plus your account being in the target's
  local Administrators group (domain admin or LAPS password). DestinationPath is relative to
  C:\ on the target — 'Temp\installer.msi' becomes C:\Temp\installer.msi.
