<#
.SYNOPSIS Remove USB root hub / enumerator devices so Windows rebuilds them on next boot. Workstation will restart.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Import-Module -Name PnpDevice -ErrorAction SilentlyContinue

    $usbClasses = @('USB','USBDevice','HIDClass','Mouse','Keyboard')
    $removed = 0
    $targeted = 0
    $failures = @()
    Get-PnpDevice -Class $usbClasses -ErrorAction SilentlyContinue |
        Where-Object { $_.Status -eq 'OK' -and $_.InstanceId -like 'USB\ROOT_HUB*' } |
        ForEach-Object {
            $targeted++
            $instanceId = $_.InstanceId
            try {
                & pnputil.exe /remove-device $instanceId 2>&1 | Out-Null
                if ($LASTEXITCODE -ne 0) {
                    throw "pnputil.exe exited with code $LASTEXITCODE"
                }
                $removed++
            } catch {
                $failures += "${instanceId}: $($_.Exception.Message)"
            }
        }

    # Be conservative: only schedule the forced reboot if every targeted hub was
    # actually removed (and at least one was). A failed removal must not be hidden
    # behind a reboot or reported as success.
    $restartScheduled = $false
    if ($targeted -gt 0 -and $failures.Count -eq 0) {
        Write-Information 'Scheduling restart in 30 seconds...' -InformationAction Continue
        Start-Process -FilePath 'shutdown.exe' -ArgumentList '/r /t 30 /c "USB port fix applied. Workstation restarting."'
        $restartScheduled = $true
    }

    $result = [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        UsbHubsRemoved = $removed
        RestartScheduled = $restartScheduled
    }
    $result

    if ($failures.Count -gt 0) {
        throw "USB hub removal failed for $($failures.Count) of $targeted device(s); reboot not scheduled. $($failures -join '; ')"
    }
} -ErrorAction Stop
