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

Write-Information "Scheduling restart of $ComputerName in $DelaySeconds seconds..."
& shutdown.exe /r /m "\\$ComputerName" /t $DelaySeconds /c $msg /f
if ($LASTEXITCODE -ne 0) {
    throw "shutdown.exe returned $LASTEXITCODE"
}

Write-Information "Restart scheduled. To abort: shutdown /a /m \\$ComputerName"

[pscustomobject]@{
    ComputerName    = $ComputerName
    RestartScheduled = $true
    DelaySeconds    = $DelaySeconds
    AbortCommand    = "shutdown /a /m \\$ComputerName"
}
