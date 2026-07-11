<#
.SYNOPSIS Enumerate every installed printer on the target.
.NOTES
  IsDefault is a PER-USER HKCU setting. Evaluating Win32_Printer.Default inside the WinRM
  session reads it in the CONNECTING ADMIN's context (not the target user's), and a WQL
  -Filter on the printer name mangles the backslashes in \\server\printer names. Both make
  the default flag wrong. Instead we resolve the target user's SID, load their hive if needed,
  read the authoritative default from ...\Windows\Device, and compare names directly (no WQL).
  This is best-effort: the printer listing is never failed just because the default can't be
  determined.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    param($targetUser)

    $defaultPrinterName = $null
    $sid                = $null
    $loadedHive         = $false

    try {
        if ($targetUser) {
            try {
                $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
            } catch { $sid = $null }
        } else {
            # No explicit user: fall back to whoever is interactively logged in, if anyone.
            $active = (Get-CimInstance -ClassName Win32_ComputerSystem -ErrorAction SilentlyContinue).UserName
            if ($active) {
                try {
                    $sid = (New-Object System.Security.Principal.NTAccount($active)).Translate([System.Security.Principal.SecurityIdentifier]).Value
                } catch { $sid = $null }
            }
        }

        if ($sid) {
            $hiveKey = "Registry::HKEY_USERS\$sid"
            if (-not (Test-Path $hiveKey)) {
                # User's hive not loaded (e.g. not logged in): load it from their profile.
                $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction SilentlyContinue).ProfileImagePath
                if ($profilePath) {
                    $ntuser = Join-Path $profilePath 'NTUSER.DAT'
                    if (Test-Path $ntuser) {
                        $null = reg load "HKU\$sid" $ntuser 2>&1
                        if ($LASTEXITCODE -eq 0) { $loadedHive = $true }
                    }
                }
            }

            if (Test-Path $hiveKey) {
                $device = (Get-ItemProperty -Path "$hiveKey\Software\Microsoft\Windows NT\CurrentVersion\Windows" -Name 'Device' -ErrorAction SilentlyContinue).Device
                if ($device) {
                    # Device format: "<PrinterName>,winspool,<PortName>". Split from the right so a
                    # comma in the printer name doesn't corrupt the parse; no WQL involved, so
                    # backslashes in \\server\printer names are preserved.
                    $parts = $device -split ','
                    if ($parts.Count -ge 3) {
                        $defaultPrinterName = ($parts[0..($parts.Count - 3)]) -join ','
                    } else {
                        $defaultPrinterName = $parts[0]
                    }
                }
            }
        }
    } catch {
        $defaultPrinterName = $null
    } finally {
        if ($loadedHive -and $sid) {
            [gc]::Collect()
            [gc]::WaitForPendingFinalizers()
            $null = reg unload "HKU\$sid" 2>&1
        }
    }

    Get-Printer | ForEach-Object {
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Name         = $_.Name
            Driver       = $_.DriverName
            Port         = $_.PortName
            Shared       = $_.Shared
            Type         = $_.Type.ToString()
            IsDefault    = [bool]($defaultPrinterName -and ($_.Name -eq $defaultPrinterName))
        }
    }
} -ArgumentList $UserName -ErrorAction Stop
