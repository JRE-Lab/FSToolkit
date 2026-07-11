<#
.SYNOPSIS
  Autoruns-with-suspicion-scoring. Same persistence surface as get-autoruns.ps1, but each
  entry gets SuspicionLevel (None/Low/Medium/High) + SuspicionReasons so an operator can
  triage unusual persistence at a glance.
.DESCRIPTION
  Heuristics (each adds points):
    +1  binary in %APPDATA% / %LOCALAPPDATA% / %TEMP%
    +1  binary path contains random-looking name (8+ alphanumeric chars no vowels, or GUID-ish)
    +2  binary is unsigned (Authenticode)
    +3  entry is a WMI permanent event subscription
  Score: 0 = None, 1 = Low, 2 = Medium, 3+ = High.

  Read-only. Intended as a companion to tech.autoruns — use that for a clean list, this one
  when you suspect something's hiding.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [ValidateSet('All','Suspicious')] [string] $Show = 'All'
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $Show, $UserName -ScriptBlock {
    param($Show, $UserName)

    # reg.exe load/unload return non-zero for expected cases handled below via $LASTEXITCODE; on the
    # loopback in-process path this inherits Stop + PS7's default $PSNativeCommandUseErrorActionPreference
    # =$true, which would throw before our check and leak the loaded hive. Disable it here.
    $PSNativeCommandUseErrorActionPreference = $false

    $rows = New-Object System.Collections.Generic.List[object]

    function Get-BinaryFromCommand([string]$cmd) {
        if ([string]::IsNullOrWhiteSpace($cmd)) { return $null }
        $c = $cmd.Trim().Trim('"')
        # Strip args
        if ($c -match '^(?<bin>.+?\.(exe|cmd|bat|ps1|dll|vbs|js))') { $c = $Matches.bin.Trim('"') }
        elseif ($c -match '^(?<bin>[^\s]+)') { $c = $Matches.bin.Trim('"') }
        # Expand environment variables
        [Environment]::ExpandEnvironmentVariables($c)
    }

    function Score-Entry([string]$command, [string]$location) {
        $score = 0
        $reasons = @()

        if ($location -like 'WMI*') {
            $score += 3
            $reasons += 'WMI permanent event subscription (red flag — very rare legitimately)'
        }

        $bin = Get-BinaryFromCommand $command
        if ($bin) {
            $lower = $bin.ToLower()

            # $TargetAppData/$TargetLocalAppData are scoped to the target end user (below),
            # not the WinRM connecting account, so appdata scoring is computed correctly.
            $adLower = if ($TargetAppData)      { $TargetAppData.ToLower() }      else { $null }
            $laLower = if ($TargetLocalAppData) { $TargetLocalAppData.ToLower() } else { $null }
            if (($adLower -and $lower -like "*$adLower*") -or
                ($laLower -and $lower -like "*$laLower*") -or
                $lower -like "*\temp\*" -or
                $lower -like "*\windows\temp\*") {
                $score += 1
                $reasons += 'binary lives in a user-writable temp/appdata path'
            }

            $fileName = Split-Path -Path $bin -Leaf -ErrorAction SilentlyContinue
            if ($fileName -and ($fileName -match '^[a-zA-Z0-9]{12,}\.' -and $fileName -notmatch '[aeiouAEIOU]{1,}')) {
                $score += 1
                $reasons += 'binary has a random-looking name'
            }
            if ($fileName -and $fileName -match '^\{[0-9a-fA-F\-]{32,}\}') {
                $score += 1
                $reasons += 'binary has a GUID-style name'
            }

            if (Test-Path -LiteralPath $bin -ErrorAction SilentlyContinue) {
                # Some persistence binaries — notably EDR agents like Cortex XDR (xdrhealth.exe) —
                # lock their own files and deny read sharing, so Get-AuthenticodeSignature throws a
                # TERMINATING file-in-use exception that -ErrorAction SilentlyContinue does NOT
                # suppress (under $ErrorActionPreference='Stop' it aborts the whole audit). Wrap it
                # so one locked file can't kill the run; treat an unreadable signature as unknown.
                try {
                    $sig = Get-AuthenticodeSignature -LiteralPath $bin -ErrorAction Stop
                    if ($sig -and $sig.Status -ne 'Valid') {
                        $score += 2
                        $reasons += "unsigned or invalid signature (status=$($sig.Status))"
                    }
                } catch {
                    $reasons += 'signature could not be read (file locked/inaccessible)'
                }
            }
        }

        $level = switch ($score) {
            0       { 'None' }
            1       { 'Low' }
            2       { 'Medium' }
            default { 'High' }
        }
        return @{ Score = $score; Level = $level; Reasons = ($reasons -join '; ') }
    }

    function Add-Row($location, $name, $command, $user) {
        $s = Score-Entry $command $location
        $rows.Add([pscustomobject]@{
            ComputerName     = $env:COMPUTERNAME
            Location         = $location
            Name             = $name
            Command          = $command
            User             = $user
            SuspicionLevel   = $s.Level
            SuspicionScore   = $s.Score
            SuspicionReasons = $s.Reasons
        })
    }

    # --- Scope per-user reads to the TARGET user, not the WinRM connecting account -------------
    # Over remoting the scriptblock runs as the technician/admin, so HKCU: and %APPDATA% resolve
    # to that account (a silent false negative for a security-triage tool). Resolve $UserName's
    # SID + profile and, if their hive isn't already loaded, load NTUSER.DAT so HKCU Run/RunOnce
    # and appdata-based scoring reflect the end user actually being triaged. If no user is given
    # or the name can't be resolved we fall back to the connecting account's context and warn.
    $TargetAppData      = $env:APPDATA
    $TargetLocalAppData = $env:LOCALAPPDATA
    $perUserRoot        = 'HKCU:'
    $perUserLabel       = $env:USERNAME
    $loadedSid          = $null      # non-null => WE loaded the hive and must unload it

    if (-not [string]::IsNullOrWhiteSpace($UserName)) {
        $sid = $null
        try {
            $sid = (New-Object System.Security.Principal.NTAccount($UserName)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch {
            # NTAccount translate can throw (unresolvable / offline domain); fall back to matching
            # a local profile by its folder leaf name.
            $leaf = ($UserName -split '\\')[-1]
            Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList' -ErrorAction SilentlyContinue | ForEach-Object {
                $pip = (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).ProfileImagePath
                if ($pip -and (Split-Path $pip -Leaf) -ieq $leaf) { $sid = $_.PSChildName }
            }
        }

        $profilePath = $null
        if ($sid) {
            $profilePath = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction SilentlyContinue).ProfileImagePath
        }

        if ($sid -and $profilePath) {
            $TargetAppData      = Join-Path $profilePath 'AppData\Roaming'
            $TargetLocalAppData = Join-Path $profilePath 'AppData\Local'
            $perUserLabel       = $UserName

            if (-not (Test-Path "Registry::HKEY_USERS\$sid")) {
                $ntuser = Join-Path $profilePath 'NTUSER.DAT'
                if (Test-Path -LiteralPath $ntuser) {
                    & reg.exe load "HKU\$sid" "$ntuser" *>$null
                    if ($LASTEXITCODE -eq 0) { $loadedSid = $sid }
                }
            }

            if (Test-Path "Registry::HKEY_USERS\$sid") {
                $perUserRoot = "Registry::HKEY_USERS\$sid"
            } else {
                Write-Warning "Could not load registry hive for '$UserName' (SID $sid); per-user Run/RunOnce fell back to the connecting account."
                $perUserLabel = $env:USERNAME
            }
        } else {
            Write-Warning "Could not resolve user '$UserName' on $env:COMPUTERNAME; per-user autoruns read from the connecting account's context."
        }
    }

    try {

    # Same data sources as get-autoruns.ps1
    $runKeys = @(
        @{Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run';          Scope='HKLM\Run';          User='ALL'}
        @{Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce';      Scope='HKLM\RunOnce';      User='ALL'}
        @{Path='HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run';     Scope='HKLM\WOW6432\Run';     User='ALL'}
        @{Path='HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce'; Scope='HKLM\WOW6432\RunOnce'; User='ALL'}
        @{Path="$perUserRoot\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";     Scope='HKCU\Run';     User=$perUserLabel}
        @{Path="$perUserRoot\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"; Scope='HKCU\RunOnce'; User=$perUserLabel}
    )
    foreach ($k in $runKeys) {
        if (Test-Path $k.Path) {
            $props = Get-ItemProperty -Path $k.Path -ErrorAction SilentlyContinue
            foreach ($p in $props.PSObject.Properties) {
                if ($p.Name -notmatch '^PS') {
                    Add-Row $k.Scope $p.Name $p.Value $k.User
                }
            }
        }
    }

    $startupPaths = @(
        @{Path = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp"; Scope='Startup (All Users)'; User='ALL'}
        @{Path = "$TargetAppData\Microsoft\Windows\Start Menu\Programs\Startup";    Scope='Startup (User)';     User=$perUserLabel}
    )
    foreach ($sp in $startupPaths) {
        if (Test-Path $sp.Path) {
            Get-ChildItem -Path $sp.Path -File -ErrorAction SilentlyContinue | ForEach-Object {
                Add-Row $sp.Scope $_.Name $_.FullName $sp.User
            }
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

    # WMI permanent event subscriptions — the classic APT persistence. Usually empty.
    try {
        Get-CimInstance -Namespace root/subscription -ClassName __FilterToConsumerBinding -ErrorAction Stop |
            ForEach-Object {
                $cons = $_.Consumer.ToString()
                Add-Row 'WMI subscription' $cons $cons 'SYSTEM'
            }
    } catch { }

    if ($Show -eq 'Suspicious') {
        $rows | Where-Object { $_.SuspicionScore -gt 0 } | Sort-Object SuspicionScore -Descending
    } else {
        $rows | Sort-Object @{Expression='SuspicionScore';Descending=$true}, 'Location', 'Name'
    }

    }
    finally {
        # Unload only a hive WE loaded (never one Windows loaded because the user is signed in).
        if ($loadedSid) {
            [gc]::Collect()
            [gc]::WaitForPendingFinalizers()
            & reg.exe unload "HKU\$loadedSid" *>$null
        }
    }
} -ErrorAction Stop
