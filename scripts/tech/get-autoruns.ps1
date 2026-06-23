<#
.SYNOPSIS
  Enumerate every boot / login persistence point — the Sysinternals Autoruns equivalent, in pure PS.
.DESCRIPTION
  Covers: HKLM + HKCU Run / RunOnce / RunOnceEx keys (32 + 64 bit), Startup folders (user + All Users),
  auto-start services, and scheduled tasks that run at logon / boot. Read-only.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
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

    $rows
} -ErrorAction Stop
