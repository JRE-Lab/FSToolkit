WHEN TO USE
  Before reinstalling the SCCM client. When Get-CimInstance queries return "Invalid class"
  or "Provider Load Failure". When hardware inventory from SCCM stops coming in.

WHAT IT DOES
  Rebuilds the WMI repository. Resets winmgmt, re-registers all the MOF and DLL providers,
  compiles the core schema back in.

WHAT IT DOES NOT DO
  Does not fix networking-layer issues masquerading as WMI problems. If Test-WSMan fails
  against the target, fix WinRM first; WMI repair won't help.

GOTCHAS
  Destructive — will invalidate the stale repository and rebuild from scratch. Third-party
  WMI providers (Dell Command | Monitor, HP agents) may need to be reinstalled after.
  Reboot recommended before trusting the result.
