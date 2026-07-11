<#
.SYNOPSIS
  Enumerate every boot / login persistence point — the Sysinternals Autoruns equivalent, in pure PS.
.DESCRIPTION
  Covers: HKLM + HKCU Run / RunOnce / RunOnceEx keys (32 + 64 bit), Startup folders (user + All Users),
  auto-start services, and scheduled tasks that run at logon / boot. Read-only.
.NOTES
  The per-user surface (HKCU Run/RunOnce and the user's Startup folder) is scoped to the TARGET user,
  not the connecting admin. The scriptblock runs as the connecting account over WinRM, so HKCU:,
  $env:USERNAME and $env:APPDATA would resolve to the technician/admin hive, silently missing the
  logged-on end user's persistence. We resolve the target user's SID (explicit -UserName, else whoever
  is interactively logged in), load their NTUSER.DAT hive under HKEY_USERS if it isn't already mounted,
  read Run/RunOnce and the Startup folder from there, then unload. Machine-wide sources (HKLM Run keys,
  All-Users Startup, auto-start services, logon/boot scheduled tasks) are always enumerated regardless
  of any user.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param($targetUser)

    # reg.exe load/unload return non-zero for benign/expected cases and are handled below via
    # $LASTEXITCODE. On the loopback (in-process) path this scriptblock inherits $ErrorActionPreference
    # ='Stop', and PS7 defaults $PSNativeCommandUseErrorActionPreference=$true, which would promote a
    # non-zero reg exit to a terminating error before our check — turning graceful degradation into a
    # hard failure and leaking a loaded hive. Disable that here (matches get-logged-in-users.ps1).
    $PSNativeCommandUseErrorActionPreference = $false

    $rows = New-Object System.Collections.Generic.List[object]

    function Add-Row($location, $name, $command, $user) {
        $rows.Add([pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Location     = $location
            Name         = $name
            Command      = $command
            User         = $user
        })
    }

    # --- Machine-wide Run / RunOnce (HKLM, 32 + 64 bit). Independent of any user. ---
    $machineRunKeys = @(
        @{Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run';          Scope='HKLM\Run'}
        @{Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce';      Scope='HKLM\RunOnce'}
        @{Path='HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run';     Scope='HKLM\WOW6432\Run'}
        @{Path='HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce'; Scope='HKLM\WOW6432\RunOnce'}
    )
    foreach ($k in $machineRunKeys) {
        if (Test-Path $k.Path) {
            $props = Get-ItemProperty -Path $k.Path -ErrorAction SilentlyContinue
            foreach ($p in $props.PSObject.Properties) {
                if ($p.Name -notmatch '^PS') {
                    Add-Row $k.Scope $p.Name $p.Value 'ALL'
                }
            }
        }
    }

    # --- Per-user Run / RunOnce + user Startup folder, scoped to the TARGET user. ---
    # Resolve the target user (explicit -UserName; otherwise whoever is interactively logged in).
    $resolvedUser = $null
    if ($targetUser) {
        $resolvedUser = $targetUser
    } else {
        $active = (Get-CimInstance -ClassName Win32_ComputerSystem -ErrorAction SilentlyContinue).UserName
        if ($active) { $resolvedUser = $active }
    }

    $sid = $null
    if ($resolvedUser) {
        try {
            $sid = (New-Object System.Security.Principal.NTAccount($resolvedUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch {
            Write-Warning "Could not resolve user '$resolvedUser' to a SID; per-user autoruns skipped: $($_.Exception.Message)"
        }
    } else {
        Write-Warning 'No target user supplied and no user is interactively logged in; per-user Run keys and Startup folder skipped.'
    }

    if ($sid) {
        $hiveKey     = "Registry::HKEY_USERS\$sid"
        $loadedHive  = $false
        $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction SilentlyContinue).ProfileImagePath
        try {
            # Load the user's hive under HKEY_USERS if it isn't already loaded (e.g. not logged in).
            if (-not (Test-Path $hiveKey)) {
                $ntuser = if ($profilePath) { Join-Path $profilePath 'NTUSER.DAT' } else { $null }
                if ($ntuser -and (Test-Path $ntuser)) {
                    $null = reg load "HKU\$sid" $ntuser 2>&1
                    if ($LASTEXITCODE -eq 0) {
                        $loadedHive = $true
                    } else {
                        Write-Warning "Failed to load registry hive for '$resolvedUser' (SID $sid); per-user Run keys skipped."
                    }
                } else {
                    Write-Warning "Cannot locate NTUSER.DAT for '$resolvedUser' (SID $sid); per-user Run keys skipped."
                }
            }

            if (Test-Path $hiveKey) {
                $userRunKeys = @(
                    @{Path="$hiveKey\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";     Scope='HKCU\Run'}
                    @{Path="$hiveKey\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"; Scope='HKCU\RunOnce'}
                )
                foreach ($k in $userRunKeys) {
                    if (Test-Path $k.Path) {
                        $props = Get-ItemProperty -Path $k.Path -ErrorAction SilentlyContinue
                        foreach ($p in $props.PSObject.Properties) {
                            if ($p.Name -notmatch '^PS') {
                                Add-Row $k.Scope $p.Name $p.Value $resolvedUser
                            }
                        }
                    }
                }
            }

            # Per-user Startup folder from the target user's own profile (AppData\Roaming = $env:APPDATA).
            if ($profilePath) {
                $userStartup = Join-Path $profilePath 'AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup'
                if (Test-Path $userStartup) {
                    Get-ChildItem -Path $userStartup -File -ErrorAction SilentlyContinue | ForEach-Object {
                        Add-Row 'Startup (User)' $_.Name $_.FullName $resolvedUser
                    }
                }
            }
        } finally {
            if ($loadedHive) {
                # Release handles before unloading, or reg unload fails with "being used by another process".
                [gc]::Collect()
                [gc]::WaitForPendingFinalizers()
                $null = reg unload "HKU\$sid" 2>&1
            }
        }
    }

    # --- All-Users Startup folder (machine-wide). ---
    $allUsersStartup = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp"
    if (Test-Path $allUsersStartup) {
        Get-ChildItem -Path $allUsersStartup -File -ErrorAction SilentlyContinue | ForEach-Object {
            Add-Row 'Startup (All Users)' $_.Name $_.FullName 'ALL'
        }
    }

    Get-CimInstance -ClassName Win32_Service -ErrorAction SilentlyContinue |
        Where-Object { $_.StartMode -in 'Auto','Auto, Delayed Start' -and $_.PathName } |
        ForEach-Object { Add-Row 'Service (auto)' $_.Name $_.PathName $_.StartName }

    Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object {
        $_.State -ne 'Disabled' -and ($_.Triggers.Count -gt 0) -and (
            $_.Triggers | Where-Object { $_.CimClass.CimClassName -in 'MSFT_TaskLogonTrigger','MSFT_TaskBootTrigger' }
        )
    } | ForEach-Object {
        $task = $_
        $cmd = ($task.Actions | Where-Object { $_.CimClass.CimClassName -eq 'MSFT_TaskExecAction' } |
                Select-Object -First 1).Execute
        Add-Row 'Scheduled task' "$($task.TaskPath)$($task.TaskName)" $cmd ($task.Principal.UserId)
    }

    $rows
} -ErrorAction Stop
