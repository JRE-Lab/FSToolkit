<#
.SYNOPSIS
  List all sessions (active + disconnected) on a remote workstation.
.NOTES
  Uses quser.exe which is the only reliable way to get disconnected sessions remotely
  without leaning on WinRM double-hop. Output format is fixed-width, parsed by column offsets.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Write-Information "Querying sessions on $ComputerName..."

$raw = & quser.exe /server:$ComputerName 2>&1
if ($LASTEXITCODE -ne 0) {
    # quser returns non-zero when there are no sessions at all — check output to distinguish
    if ($raw -match 'No User exists') {
        Write-Information 'No active sessions on target.'
        return
    }
    throw "quser failed: $($raw -join ' ')"
}

# Skip header row
$lines = $raw | Select-Object -Skip 1

foreach ($line in $lines) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }

    # Fixed-width columns from quser: USERNAME / SESSIONNAME / ID / STATE / IDLE / LOGON TIME
    # The first char is '>' for the current session — trim it.
    $clean = $line.TrimStart('>', ' ')

    # Split on 2+ spaces — quser pads columns with spaces
    $parts = $clean -split '\s{2,}'
    if ($parts.Count -lt 5) { continue }

    [pscustomobject]@{
        ComputerName = $ComputerName
        UserName     = $parts[0].Trim()
        SessionName  = $parts[1].Trim()
        SessionId    = $parts[2].Trim()
        State        = $parts[3].Trim()
        IdleTime     = if ($parts.Count -ge 5) { $parts[4].Trim() } else { '' }
        LogonTime    = if ($parts.Count -ge 6) { $parts[5].Trim() } else { '' }
    }
}
