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
# quser.exe returns a non-zero exit code for the benign "no sessions" case, which we handle below
# via $LASTEXITCODE. In PowerShell 7 $PSNativeCommandUseErrorActionPreference defaults to $true,
# which would promote that exit code to a terminating error under 'Stop' BEFORE our check runs.
# Turn it off so the graceful no-sessions path stays reachable.
$PSNativeCommandUseErrorActionPreference = $false

Write-Information "Querying sessions on $ComputerName..."

# quser rejects "/server:." (the loopback alias the orchestrator normalizes local targets to) with
# "Access is denied". For a local/loopback target, query with no /server so it runs against this box.
$isLocalTarget = [string]::IsNullOrWhiteSpace($ComputerName) -or
                 $ComputerName -eq '.' -or $ComputerName -ieq 'localhost' -or $ComputerName -eq '127.0.0.1' -or
                 ($ComputerName.Split('.')[0]) -ieq $env:COMPUTERNAME
if ($isLocalTarget) {
    $raw = & quser.exe 2>&1
} else {
    $raw = & quser.exe /server:$ComputerName 2>&1
}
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
    $parts = @($clean -split '\s{2,}' | ForEach-Object { $_.Trim() })
    if ($parts.Count -lt 4) { continue }

    # For DISCONNECTED sessions the SESSIONNAME column is blank, which collapses
    # under the whitespace split and shifts every later field left by one. Detect
    # the shift: if the token following the username is purely numeric, it is the
    # SESSIONID (SESSIONNAME was blank) — re-map fields accordingly.
    $userName = $parts[0]
    if ($parts[1] -match '^\d+$') {
        # Disconnected: USERNAME / ID / STATE / IDLE / LOGON TIME (no SESSIONNAME)
        $sessionName = ''
        $sessionId   = $parts[1]
        $state       = if ($parts.Count -ge 3) { $parts[2] } else { '' }
        $idleTime    = if ($parts.Count -ge 4) { $parts[3] } else { '' }
        $logonTime   = if ($parts.Count -ge 5) { $parts[4] } else { '' }
    } else {
        # Active: USERNAME / SESSIONNAME / ID / STATE / IDLE / LOGON TIME
        if ($parts.Count -lt 5) { continue }
        $sessionName = $parts[1]
        $sessionId   = $parts[2]
        $state       = $parts[3]
        $idleTime    = if ($parts.Count -ge 5) { $parts[4] } else { '' }
        $logonTime   = if ($parts.Count -ge 6) { $parts[5] } else { '' }
    }

    [pscustomobject]@{
        ComputerName = $ComputerName
        UserName     = $userName
        SessionName  = $sessionName
        SessionId    = $sessionId
        State        = $state
        IdleTime     = $idleTime
        LogonTime    = $logonTime
    }
}
