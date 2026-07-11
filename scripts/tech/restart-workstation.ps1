<#
.SYNOPSIS
  Force a restart of a remote workstation with a configurable delay.
.NOTES
  Uses shutdown.exe /m for remote trigger. The /t parameter gives the end-user time to save work.
  Operator can abort via `shutdown /a /m \\computer` if needed before the timer expires.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [int] $DelaySeconds = 60
)

$ErrorActionPreference = 'Stop'

$msg = "This computer will restart in $DelaySeconds seconds for maintenance. Please save your work."

# Determine whether the target is the local machine. The loopback shim does not
# cover shutdown.exe's /m argument, so for a local target we must run a local
# restart (no '/m \\target') to avoid building an invalid '\\.' target.
$isLocal = [string]::IsNullOrWhiteSpace($ComputerName) -or
           $ComputerName -in @('.', 'localhost', '127.0.0.1', $env:COMPUTERNAME)

Write-Information "Scheduling restart of $ComputerName in $DelaySeconds seconds..."
if ($isLocal) {
    & shutdown.exe /r /t $DelaySeconds /c $msg /f
} else {
    & shutdown.exe /r /m "\\$ComputerName" /t $DelaySeconds /c $msg /f
}
if ($LASTEXITCODE -ne 0) {
    throw "shutdown.exe returned $LASTEXITCODE"
}

$abortCommand = if ($isLocal) { "shutdown /a" } else { "shutdown /a /m \\$ComputerName" }
Write-Information "Restart scheduled. To abort: $abortCommand"

[pscustomobject]@{
    ComputerName    = $ComputerName
    RestartScheduled = $true
    DelaySeconds    = $DelaySeconds
    AbortCommand    = $abortCommand
}
