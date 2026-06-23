<#
.SYNOPSIS Repair C:\Windows\Fonts permissions to resolve "Access denied" font installer errors.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    & icacls.exe 'C:\Windows\Fonts' /reset /T /C | Out-Null
    & icacls.exe 'C:\Windows\Fonts' /grant 'BUILTIN\Users:(RX)' /T /C | Out-Null
    & icacls.exe 'C:\Windows\Fonts' /grant 'NT AUTHORITY\Authenticated Users:(M)' /T /C | Out-Null
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; FontFolderFixed = $true }
} -ErrorAction Stop
