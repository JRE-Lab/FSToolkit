<#
.SYNOPSIS
  Force logoff of the currently active user session on a remote workstation.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

# Find the active session ID
$raw = & quser.exe /server:$ComputerName 2>&1
if ($LASTEXITCODE -ne 0) { throw "quser failed on $ComputerName" }

$activeLine = $raw | Select-String -Pattern '\sActive\s' | Select-Object -First 1
if (-not $activeLine) {
    Write-Warning "No Active session found on $ComputerName"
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
