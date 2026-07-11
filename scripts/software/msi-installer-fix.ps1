<#
.SYNOPSIS Re-register the Windows Installer service. Restart required after.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Write-Information 'Stopping MSI service...' -InformationAction Continue
    Stop-Service -Name msiserver -Force -ErrorAction SilentlyContinue

    & msiexec.exe /unregister | Out-Null
    $unregisterExit = $LASTEXITCODE
    Start-Sleep -Seconds 1
    & msiexec.exe /regserver | Out-Null
    $regserverExit = $LASTEXITCODE

    Write-Information 'Starting MSI service...' -InformationAction Continue
    Start-Service -Name msiserver -ErrorAction SilentlyContinue
    $serviceStarted = $?

    # Derive the outcome from the actual results rather than assuming success:
    # both msiexec re-registration calls must have exited 0 and the service must
    # have started. Otherwise the re-registration genuinely failed.
    $msiRegistered = ($unregisterExit -eq 0) -and ($regserverExit -eq 0) -and $serviceStarted

    if (-not $msiRegistered) {
        throw "Windows Installer re-registration failed (msiexec /unregister exit=$unregisterExit, /regserver exit=$regserverExit, msiserver service started=$serviceStarted). Windows Installer was NOT re-registered."
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        MsiRegistered = $msiRegistered
        RestartRequired = $true
    }
} -ErrorAction Stop
