<#
.SYNOPSIS Enable PowerShell remoting on the target.
.NOTES
  Requires existing admin access via some other channel (WMI, PsExec). This script uses WMI's
  Win32_Process Create to run Enable-PSRemoting remotely without needing WinRM first.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

$command = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Enable-PSRemoting -Force -SkipNetworkProfileCheck"'
Write-Information "Invoking Enable-PSRemoting on $ComputerName via WMI..." -InformationAction Continue

$result = Invoke-CimMethod -ComputerName $ComputerName -ClassName Win32_Process -MethodName Create `
    -Arguments @{ CommandLine = $command } -ErrorAction Stop

[pscustomobject]@{
    ComputerName = $ComputerName
    WmiReturnCode = $result.ReturnValue
    ProcessId = $result.ProcessId
    Success = ($result.ReturnValue -eq 0)
}
