<#
.SYNOPSIS Repair BGInfo wallpaper display when output is blank or garbled.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    param($targetUser)

    Get-Process -Name 'Bginfo*' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

    # Resolve the TARGET user's profile so we clear their wallpaper cache, not the account
    # the WinRM scriptblock runs as (technician/admin or SYSTEM). ProfileList lookup by SID
    # is more reliable than string-concatenating a path.
    $profilePath = if ($targetUser) {
        $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction Stop).ProfileImagePath
    } else {
        # Fallback: repair for whoever is currently logged in at the console.
        $active = Get-CimInstance -ClassName Win32_ComputerSystem | Select-Object -ExpandProperty UserName
        if ($active) {
            $sid = (New-Object System.Security.Principal.NTAccount($active)).Translate([System.Security.Principal.SecurityIdentifier]).Value
            (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid").ProfileImagePath
        } else {
            # No user specified and nobody logged in — there is no per-user wallpaper cache to clear.
            # Return a graceful result rather than throwing (this action does not require a user).
            return [pscustomobject]@{
                ComputerName    = $env:COMPUTERNAME
                ProfilePath     = $null
                BginfoRefreshed = $false
                TaskRan         = $false
                Note            = 'No UserName supplied and no user interactively logged in; nothing to refresh.'
            }
        }
    }

    # Clear the target user's cached Windows transcoded wallpaper so it is regenerated from
    # the current desktop wallpaper (this is what surfaces a blank/garbled BGInfo overlay).
    $wallpaperCache = "$profilePath\AppData\Local\Microsoft\Windows\Themes\TranscodedWallpaper"
    if (Test-Path $wallpaperCache) {
        Remove-Item $wallpaperCache -Force -ErrorAction SilentlyContinue
    }
    # Derive success from a post-check, not a hardcoded value: the cache is gone if it was
    # removed OR was never present; still present means the removal failed (e.g. access denied).
    $cacheCleared = -not (Test-Path $wallpaperCache)

    # Re-run the BGInfo refresh scheduled task (if one is configured for this fleet).
    $task = Get-ScheduledTask -TaskName 'BGInfo*' -ErrorAction SilentlyContinue | Select-Object -First 1
    $taskRan = $false
    if ($task) {
        Start-ScheduledTask -TaskName $task.TaskName -ErrorAction SilentlyContinue
        $taskRan = $?
    }

    [pscustomobject]@{
        ComputerName    = $env:COMPUTERNAME
        ProfilePath     = $profilePath
        BginfoRefreshed = $cacheCleared
        TaskRan         = $taskRan
    }
} -ArgumentList $UserName -ErrorAction Stop
