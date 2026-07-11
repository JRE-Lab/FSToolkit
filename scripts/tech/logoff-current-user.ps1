<#
.SYNOPSIS
  Force logoff of the currently active user session on a remote workstation.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

# Find the active session ID. quser exits non-zero with "No User exists" when nobody is signed in —
# that is a normal, empty state (nothing to log off), not a failure, so report it gracefully.
$raw = & quser.exe /server:$ComputerName 2>&1
if ($LASTEXITCODE -ne 0) {
    if ("$raw" -match 'No User exists') {
        [pscustomobject]@{ ComputerName = $ComputerName; SessionId = $null; LoggedOff = $false; Note = 'No user is currently signed in; nothing to log off.' }
        return
    }
    throw "quser failed on ${ComputerName}: $($raw -join ' ')"
}

$activeLine = $raw | Select-String -Pattern '\sActive\s' | Select-Object -First 1
if (-not $activeLine) {
    [pscustomobject]@{ ComputerName = $ComputerName; SessionId = $null; LoggedOff = $false; Note = 'No Active session found; nothing to log off.' }
    return
}

# Session ID is the 3rd whitespace-separated token (after potentially-leading '>')
$clean = $activeLine.Line.TrimStart('>', ' ')
$parts = $clean -split '\s{2,}'
$sessionId = $parts[2].Trim()

Write-Information "Logging off session $sessionId on $ComputerName..."
& logoff.exe $sessionId /server:$ComputerName
if ($LASTEXITCODE -ne 0) { throw "logoff.exe returned $LASTEXITCODE" }

[pscustomobject]@{
    ComputerName = $ComputerName
    SessionId    = $sessionId
    LoggedOff    = $true
}
