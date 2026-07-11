<#
.SYNOPSIS
  Show the default printer for a specific (logged-in) user on a remote workstation.
.NOTES
  The default printer is a PER-USER HKCU setting. Querying Win32_Printer.Default inside
  the WinRM session evaluates the flag in the CONNECTING ADMIN's context, not the target
  user's, so it reports the wrong (usually empty) default. Instead we resolve the target
  user's SID, load their hive if it is not already present under HKEY_USERS, and read the
  authoritative per-user default from ...\Windows\Device.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    param($targetUser)

    # reg load/unload return non-zero for expected cases handled below via $LASTEXITCODE; on the
    # loopback in-process path this inherits Stop + PS7's default $PSNativeCommandUseErrorActionPreference
    # =$true, which would throw before our check and leak the loaded hive. Disable it here.
    $PSNativeCommandUseErrorActionPreference = $false

    # Resolve the target user's SID. The default printer lives in the user's own hive,
    # so we must scope to that user rather than the admin running the WinRM session.
    $sid = $null
    if ($targetUser) {
        try {
            $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch {
            throw "Could not resolve user '$targetUser' to a SID: $($_.Exception.Message)"
        }
    } else {
        # Fallback: whoever is interactively logged in right now.
        $active = Get-CimInstance -ClassName Win32_ComputerSystem | Select-Object -ExpandProperty UserName
        if (-not $active) {
            # No user specified and nobody logged in: there is genuinely no per-user default printer.
            # Return a graceful informational row rather than failing the whole action.
            return [pscustomobject]@{
                ComputerName = $env:COMPUTERNAME
                HasDefault   = $false
                PrinterName  = $null
                DriverName   = $null
                PortName     = $null
                Network      = $null
                Note         = 'No UserName supplied and no user interactively logged in.'
            }
        }
        $sid = (New-Object System.Security.Principal.NTAccount($active)).Translate([System.Security.Principal.SecurityIdentifier]).Value
    }

    # Load the user's hive under HKEY_USERS if it isn't already loaded (e.g. user not logged in).
    $hiveKey    = "Registry::HKEY_USERS\$sid"
    $loadedHive = $false
    if (-not (Test-Path $hiveKey)) {
        $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction Stop).ProfileImagePath
        $ntuser = Join-Path $profilePath 'NTUSER.DAT'
        if (-not (Test-Path $ntuser)) {
            throw "Cannot locate the user's registry hive at $ntuser."
        }
        $null = reg load "HKU\$sid" $ntuser 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to load registry hive for user (SID $sid)."
        }
        $loadedHive = $true
    }

    try {
        $device = (Get-ItemProperty -Path "$hiveKey\Software\Microsoft\Windows NT\CurrentVersion\Windows" -Name 'Device' -ErrorAction SilentlyContinue).Device

        if (-not $device) {
            Write-Warning 'No default printer set for this user.'
            $result = [pscustomobject]@{
                ComputerName = $env:COMPUTERNAME
                HasDefault   = $false
                PrinterName  = $null
                DriverName   = $null
                PortName     = $null
                Network      = $null
            }
        } else {
            # Device value format: "<PrinterName>,winspool,<PortName>". Split from the right
            # so a comma in the printer name does not corrupt the parse.
            $parts = $device -split ','
            if ($parts.Count -ge 3) {
                $printerName = ($parts[0..($parts.Count - 3)]) -join ','
                $portName    = $parts[-1]
            } else {
                $printerName = $parts[0]
                $portName    = $null
            }

            # Enrich with machine-wide printer metadata (DriverName/Network). Use Where-Object,
            # not a WQL -Filter, so backslashes in network printer names aren't mangled. This is
            # best-effort: a per-user network connection may not enumerate in this context.
            $printer = Get-CimInstance -ClassName Win32_Printer -ErrorAction SilentlyContinue |
                       Where-Object { $_.Name -eq $printerName } | Select-Object -First 1

            $result = [pscustomobject]@{
                ComputerName = $env:COMPUTERNAME
                HasDefault   = $true
                PrinterName  = $printerName
                DriverName   = if ($printer) { $printer.DriverName } else { $null }
                PortName     = if ($printer -and $printer.PortName) { $printer.PortName } else { $portName }
                Network      = if ($printer) { $printer.Network } else { $null }
            }
        }
    } finally {
        if ($loadedHive) {
            [gc]::Collect()
            [gc]::WaitForPendingFinalizers()
            $null = reg unload "HKU\$sid" 2>&1
        }
    }

    $result
} -ArgumentList $UserName -ErrorAction Stop
