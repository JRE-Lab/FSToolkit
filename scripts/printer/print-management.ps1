<#
.SYNOPSIS Summarize printers + queues on the target, and (for a LOCAL target) open printmanagement.msc for hands-on work.
.NOTES Returns a row per printer (status, port, queued/stuck jobs) so you see problems immediately.
       printmanagement.msc has NO command-line switch to retarget to a remote machine, so the MMC
       is only auto-opened when the target IS the local box (opening it for a remote target would
       show the OPERATOR's own printers, inviting destructive changes on the wrong machine).
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

# Pull printer + queue summary from the target.
$rows = Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    param($targetUser)

    # The default printer is a PER-USER HKCU setting; it is NOT a member of Get-Printer's
    # MSFT_Printer objects (the previous [bool]$_.Default read a non-existent property and was
    # therefore $false for every printer, including the real default). Resolve the target user's
    # own default-printer name from their hive so the Default column is meaningful. Best-effort:
    # if we cannot scope to a user, leave every row Default=$false rather than fail this summary.
    $defaultPrinterName = $null
    $loadedHive = $false
    $sid = $null
    try {
        if (-not $targetUser) {
            $active = Get-CimInstance -ClassName Win32_ComputerSystem -ErrorAction SilentlyContinue |
                      Select-Object -ExpandProperty UserName
            if ($active) { $targetUser = $active }
        }
        if ($targetUser) {
            $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
            $hiveKey = "Registry::HKEY_USERS\$sid"
            if (-not (Test-Path $hiveKey)) {
                $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction Stop).ProfileImagePath
                $ntuser = Join-Path $profilePath 'NTUSER.DAT'
                if (Test-Path $ntuser) {
                    $null = reg load "HKU\$sid" $ntuser 2>&1
                    if ($LASTEXITCODE -eq 0) { $loadedHive = $true }
                }
            }
            # Device value format: "<PrinterName>,winspool,<PortName>". Split from the right so a
            # comma inside the printer name does not corrupt the parse.
            $device = (Get-ItemProperty -Path "$hiveKey\Software\Microsoft\Windows NT\CurrentVersion\Windows" -Name 'Device' -ErrorAction SilentlyContinue).Device
            if ($device) {
                $parts = $device -split ','
                if ($parts.Count -ge 3) {
                    $defaultPrinterName = ($parts[0..($parts.Count - 3)]) -join ','
                } else {
                    $defaultPrinterName = $parts[0]
                }
            }
        }
    } catch {
        $defaultPrinterName = $null
    } finally {
        if ($loadedHive) {
            [gc]::Collect()
            [gc]::WaitForPendingFinalizers()
            $null = reg unload "HKU\$sid" 2>&1
        }
    }

    Get-Printer -ErrorAction SilentlyContinue | ForEach-Object {
        $jobs = @(Get-PrintJob -PrinterName $_.Name -ErrorAction SilentlyContinue)
        $stuck = @($jobs | Where-Object { $_.JobStatus -match 'Error|Blocked|Paused|Offline' }).Count
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Printer      = $_.Name
            Status       = $_.PrinterStatus
            Port         = $_.PortName
            Driver       = $_.DriverName
            Default      = [bool]($defaultPrinterName -and $_.Name -eq $defaultPrinterName)
            Queued       = $jobs.Count
            Stuck        = $stuck
            Shared       = [bool]$_.Shared
        }
    }
} -ArgumentList $UserName -ErrorAction Stop

# Convenience: open the MMC ONLY when the target is the local machine. printmanagement.msc (unlike
# compmgmt.msc) has no /computer= switch, so passing one to a remote target is silently ignored and
# the console would open on the OPERATOR's own box -- misdirecting any queue/printer changes. Skip
# the launch for remote targets; the $rows summary above already carries the remote printer data.
$shortName = ($ComputerName -split '\.')[0]
$isLocal = [string]::IsNullOrWhiteSpace($ComputerName) -or
           ($ComputerName -in @('.', 'localhost', '127.0.0.1', '::1')) -or
           ($shortName -and $shortName -ieq $env:COMPUTERNAME)
if ($isLocal) {
    try { Start-Process 'printmanagement.msc' -ErrorAction Stop } catch {}
}

$rows
