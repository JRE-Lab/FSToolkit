<#
.SYNOPSIS Clear static IP config on every enabled adapter and fall back to DHCP.
.NOTES
  The DHCP reset removes the IP on the very NIC that carries the WinRM session, which would abort
  the session mid-operation (a false "failure" result, and possibly loss of remote access if the
  box doesn't promptly re-acquire a reachable lease). To avoid that, the disruptive work is launched
  as a one-shot SYSTEM scheduled task ON THE TARGET so it survives the connection drop; this action
  returns as soon as the reset is scheduled. The target will briefly lose its network as it renews.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Adapters we intend to reset (report these to the operator).
    $upAdapters = @(Get-NetIPConfiguration |
        Where-Object { $_.NetAdapter.Status -eq 'Up' } |
        Select-Object -ExpandProperty InterfaceAlias)

    if ($upAdapters.Count -eq 0) {
        return [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME; AdaptersToReset = ''; AdapterCount = 0
            Scheduled = $false; Note = 'No adapters are Up; nothing to reset.'
        }
    }

    # The reset body runs locally on the target (as SYSTEM) so it can drop/renew the management NIC
    # without killing the WinRM session that launched it. It cleans up its own task + temp file.
    $resetScript = @'
$ErrorActionPreference = "SilentlyContinue"
Get-NetIPConfiguration | Where-Object { $_.NetAdapter.Status -eq "Up" } | ForEach-Object {
    $idx = $_.InterfaceIndex
    Set-NetIPInterface -InterfaceIndex $idx -Dhcp Enabled
    Set-DnsClientServerAddress -InterfaceIndex $idx -ResetServerAddresses
    Get-NetIPAddress -InterfaceIndex $idx -AddressFamily IPv4 |
        Where-Object { $_.PrefixOrigin -eq "Manual" } |
        Remove-NetIPAddress -Confirm:$false
}
ipconfig /release  | Out-Null
ipconfig /renew    | Out-Null
ipconfig /flushdns | Out-Null
Unregister-ScheduledTask -TaskName "FSToolkit_NetworkResetDHCP" -Confirm:$false -ErrorAction SilentlyContinue
Remove-Item -LiteralPath "$env:windir\Temp\FSTk_NetReset.ps1" -Force -ErrorAction SilentlyContinue
'@

    $scriptPath = Join-Path $env:windir 'Temp\FSTk_NetReset.ps1'
    Set-Content -Path $scriptPath -Value $resetScript -Encoding ASCII -Force

    $taskName  = 'FSToolkit_NetworkResetDHCP'
    $action    = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$scriptPath`""
    $trigger   = New-ScheduledTaskTrigger -Once -At ((Get-Date).AddSeconds(5))
    $principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
    $settings  = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null
    Start-ScheduledTask -TaskName $taskName

    [pscustomobject]@{
        ComputerName    = $env:COMPUTERNAME
        AdaptersToReset = $upAdapters -join ', '
        AdapterCount    = $upAdapters.Count
        Scheduled       = $true
        Note            = 'DHCP reset launched as a background SYSTEM task; the target will briefly drop its network while it re-acquires a lease.'
    }
} -ErrorAction Stop
