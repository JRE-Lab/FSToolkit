<#
.SYNOPSIS
  Rebuild a broken WMI repository on a remote workstation.
.NOTES
  Run this BEFORE reinstalling the SCCM client — most "SCCM is broken" problems are actually WMI.
  This takes ~30-60s and the script streams progress via Write-Information.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Recursively collect the names of currently-running services that depend on Winmgmt.
    # Stop-Service -Force below takes ALL of them down, but Start-Service -Name Winmgmt only
    # restarts Winmgmt's own dependencies (ServicesDependedOn), never its dependents
    # (DependentServices). Without this, dependents like CcmExec (SCCM client), GlobalProtect,
    # etc. are silently left stopped after the repair reports success.
    function Get-RunningDependentNames {
        param($service)
        $names = New-Object System.Collections.Generic.List[string]
        foreach ($dep in $service.DependentServices) {
            if ($dep.Status -eq 'Running') { [void]$names.Add($dep.Name) }
            foreach ($nested in (Get-RunningDependentNames $dep)) { [void]$names.Add($nested) }
        }
        $names
    }

    $winmgmt = Get-Service -Name Winmgmt -ErrorAction Stop
    $dependentsToRestore = @(Get-RunningDependentNames $winmgmt | Select-Object -Unique)
    if ($dependentsToRestore.Count -gt 0) {
        Write-Information "Will restore dependent services after repair: $($dependentsToRestore -join ', ')" -InformationAction Continue
    }

    Write-Information 'Stopping Winmgmt service...' -InformationAction Continue
    Stop-Service -Name Winmgmt -Force -ErrorAction Stop

    Write-Information 'Resetting WMI repository...' -InformationAction Continue
    & winmgmt.exe /resetrepository
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "resetrepository returned $LASTEXITCODE — falling back to salvagerepository"
        & winmgmt.exe /salvagerepository
    }

    Write-Information 'Starting Winmgmt service...' -InformationAction Continue
    Start-Service -Name Winmgmt -ErrorAction Stop

    # Restart the dependents that -Force stopped; Start-Service will not do this for us.
    $restarted = New-Object System.Collections.Generic.List[string]
    $stillStopped = New-Object System.Collections.Generic.List[string]
    foreach ($name in $dependentsToRestore) {
        Write-Information "Restarting dependent service $name..." -InformationAction Continue
        try {
            Start-Service -Name $name -ErrorAction Stop
            [void]$restarted.Add($name)
        }
        catch {
            Write-Warning "Failed to restart dependent service ${name}: $($_.Exception.Message)"
            [void]$stillStopped.Add($name)
        }
    }

    Write-Information 'Verifying WMI is responsive...' -InformationAction Continue
    $test = Get-CimInstance -ClassName Win32_OperatingSystem -ErrorAction Stop | Select-Object -First 1

    [pscustomobject]@{
        ComputerName           = $env:COMPUTERNAME
        WmiResponsive          = $null -ne $test
        OsCaption              = $test.Caption
        DependentsRestarted    = ($restarted -join ', ')
        DependentsStillStopped = ($stillStopped -join ', ')
        RepairedAt             = Get-Date
    }
} -ErrorAction Stop
