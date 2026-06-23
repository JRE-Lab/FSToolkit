<#
.SYNOPSIS Remove USB root hub / enumerator devices so Windows rebuilds them on next boot. Workstation will restart.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Import-Module -Name PnpDevice -ErrorAction SilentlyContinue

    $usbClasses = @('USB','USBDevice','HIDClass','Mouse','Keyboard')
    $removed = 0
    Get-PnpDevice -Class $usbClasses -ErrorAction SilentlyContinue |
        Where-Object { $_.Status -eq 'OK' -and $_.InstanceId -like 'USB\ROOT_HUB*' } |
        ForEach-Object {
            try {
                & pnputil.exe /remove-device $_.InstanceId 2>&1 | Out-Null
                $removed++
            } catch { }
        }

    Write-Information 'Scheduling restart in 30 seconds...' -InformationAction Continue
    Start-Process -FilePath 'shutdown.exe' -ArgumentList '/r /t 30 /c "USB port fix applied. Workstation restarting."'

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        UsbHubsRemoved = $removed
        RestartScheduled = $true
    }
} -ErrorAction Stop
