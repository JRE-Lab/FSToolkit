WHEN TO USE
  Last resort. When the target is unreachable over WinRM/SMB, no domain admin can console in,
  and you need the local Administrator password to RDP in or boot-loop troubleshoot.

WHAT IT DOES
  Queries AD for the current LAPS password attribute on the computer object.
  Marked IsSensitive=true in audit; every reveal gets a dedicated audit row tagged for
  compliance review.

WHAT IT DOES NOT DO
  Does not rotate the password. LAPS rotates on its own schedule (default 30 days).
  Does not work for machines not enrolled in LAPS.

GOTCHAS
  Requires the AD PowerShell module (RSAT) installed on the admin workstation running this tool.
  Assumes Windows LAPS (Win11/Server 2022+). Legacy Microsoft LAPS requires AdmPwd.PS module.
