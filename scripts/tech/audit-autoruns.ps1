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

Invoke-Command -ComputerName $ComputerName -ArgumentList $Show -ScriptBlock {
    param($Show)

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

            if ($lower -like "*$($env:APPDATA.ToLower())*" -or
                $lower -like "*$($env:LOCALAPPDATA.ToLower())*" -or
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
                $sig = Get-AuthenticodeSignature -LiteralPath $bin -ErrorAction SilentlyContinue
                if ($sig -and $sig.Status -ne 'Valid') {
                    $score += 2
                    $reasons += "unsigned or invalid signature (status=$($sig.Status))"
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

    # Same data sources as get-autoruns.ps1
    $runKeys = @(
        @{Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run';          Scope='HKLM\Run'}
        @{Path='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce';      Scope='HKLM\RunOnce'}
        @{Path='HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run';     Scope='HKLM\WOW6432\Run'}
        @{Path='HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce'; Scope='HKLM\WOW6432\RunOnce'}
        @{Path='HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run';          Scope='HKCU\Run'}
        @{Path='HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce';      Scope='HKCU\RunOnce'}
    )
    foreach ($k in $runKeys) {
        if (Test-Path $k.Path) {
            $props = Get-ItemProperty -Path $k.Path -ErrorAction SilentlyContinue
            foreach ($p in $props.PSObject.Properties) {
                if ($p.Name -notmatch '^PS') {
                    Add-Row $k.Scope $p.Name $p.Value ($(if ($k.Path -like 'HKCU:*') { $env:USERNAME } else { 'ALL' }))
                }
            }
        }
    }

    $startupPaths = @(
        @{Path = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp"; Scope='Startup (All Users)'}
        @{Path = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup";     Scope='Startup (User)'}
    )
    foreach ($sp in $startupPaths) {
        if (Test-Path $sp.Path) {
            Get-ChildItem -Path $sp.Path -File -ErrorAction SilentlyContinue | ForEach-Object {
                Add-Row $sp.Scope $_.Name $_.FullName ($(if ($sp.Scope -like '*User*') { $env:USERNAME } else { 'ALL' }))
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
} -ErrorAction Stop
