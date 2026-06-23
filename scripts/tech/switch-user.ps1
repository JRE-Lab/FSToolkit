<#
.SYNOPSIS Lock the remote session and present the logon screen without signing the user out.
.NOTES Equivalent to pressing Win+L remotely. User's session is preserved.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Start-Process -FilePath 'rundll32.exe' -ArgumentList 'user32.dll,LockWorkStation'
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Locked = $true }
} -ErrorAction Stop
