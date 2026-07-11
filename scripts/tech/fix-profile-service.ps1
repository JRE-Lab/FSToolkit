<#
.SYNOPSIS Repair the Default user profile so logon no longer fails with 'Profile Service'.
.NOTES
  The classic fix: take ownership of C:\Users\Default and reset its permissions to the Windows default.
  After this, a reboot is required and the affected user needs to log on with a clean slate.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $default = 'C:\Users\Default'
    if (-not (Test-Path $default)) { throw "C:\Users\Default not found on $($env:COMPUTERNAME)." }

    Write-Information 'Taking ownership of Default profile...' -InformationAction Continue
    # Native tools do NOT raise terminating errors on non-zero exit (esp. on the
    # remote PS 5.1 endpoint, where the caller's 'Stop' preference does not apply),
    # so capture and check $LASTEXITCODE explicitly instead of assuming success.
    $takeownOutput = & takeown.exe /F $default /R /D Y 2>&1
    $takeownExit   = $LASTEXITCODE
    if ($takeownExit -ne 0) {
        $detail = ($takeownOutput | Select-Object -Last 1) -join ' '
        throw "takeown.exe failed to take ownership of $default (exit code $takeownExit). $detail"
    }

    $icaclsOutput = & icacls.exe $default /reset /T /C 2>&1
    $icaclsExit   = $LASTEXITCODE
    if ($icaclsExit -ne 0) {
        $detail = ($icaclsOutput | Select-Object -Last 1) -join ' '
        throw "icacls.exe failed to reset permissions on $default (exit code $icaclsExit). $detail"
    }

    # Ensure registry marks the Default profile as non-corrupt
    $plist = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList'
    $defaultEntry = Get-ChildItem $plist -ErrorAction SilentlyContinue |
        Where-Object { (Get-ItemProperty $_.PsPath).ProfileImagePath -eq $default }
    if ($defaultEntry) {
        Remove-ItemProperty -Path $defaultEntry.PsPath -Name 'RefCount' -ErrorAction SilentlyContinue
        Remove-ItemProperty -Path $defaultEntry.PsPath -Name 'State'    -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{
        ComputerName  = $env:COMPUTERNAME
        DefaultProfileFixed = $true
        RestartRequired     = $true
    }
} -ErrorAction Stop
