<#
.SYNOPSIS Fully remove one or more user profiles — registry + filesystem.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$ProfilesToRemove
)
$ErrorActionPreference = 'Stop'

$users = $ProfilesToRemove -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
if ($users.Count -eq 0) { throw 'No valid usernames provided.' }

Invoke-Command -ComputerName $ComputerName -ArgumentList (,$users) -ScriptBlock {
    param($userList)

    $results = @()
    foreach ($u in $userList) {
        $all = @(Get-CimInstance -ClassName Win32_UserProfile)

        # Resolve the target profile robustly. An exact "C:\Users\<user>" match misses the
        # common corporate cases: AD name-collision folders (C:\Users\jsmith.CORP, jsmith.000)
        # and a redirected ProfilesDirectory (e.g. D:\Users\jsmith).
        #  1) exact default path (fast, backward-compatible)
        $profiles = @($all | Where-Object { $_.LocalPath -eq "C:\Users\$u" })

        #  2) by resolved SID — precise identity; handles suffixed folders and redirected dirs
        if ($profiles.Count -eq 0) {
            $sid = $null
            try {
                $sid = ([System.Security.Principal.NTAccount]$u).Translate([System.Security.Principal.SecurityIdentifier]).Value
            } catch { $sid = $null }
            if ($sid) { $profiles = @($all | Where-Object { $_.SID -eq $sid }) }
        }

        #  3) leaf-folder fallback for orphaned accounts (SID no longer resolvable):
        #     match a profile folder named exactly <user>, OR a "<user>.<suffix>" collision folder
        #     ONLY when that folder's SID is orphaned or resolves back to <user>. This prevents
        #     deleting a DIFFERENT account's profile that merely shares the name prefix (e.g. asking
        #     to remove 'jsmith' must not match 'jsmith.admin' belonging to another account).
        if ($profiles.Count -eq 0) {
            $profiles = @($all | Where-Object {
                $leaf = Split-Path $_.LocalPath -Leaf
                $match = $false
                if ($leaf -eq $u) {
                    $match = $true
                }
                elseif ($leaf -like ($u + '.*')) {
                    $resolved = $null
                    try { $resolved = ([System.Security.Principal.SecurityIdentifier]$_.SID).Translate([System.Security.Principal.NTAccount]).Value } catch { $resolved = $null }
                    if (-not $resolved) { $match = $true }
                    elseif (($resolved -replace '.*\\', '') -ieq $u) { $match = $true }
                }
                $match
            })
        }

        if ($profiles.Count -eq 0) {
            Write-Warning "No profile found for $u"
            $results += [pscustomobject]@{ User = $u; Removed = $false; Reason = 'Not found' }
            continue
        }
        try {
            Write-Information "Removing profile for $u ($($profiles.Count) folder(s)) ..." -InformationAction Continue
            foreach ($p in $profiles) { $p | Remove-CimInstance -ErrorAction Stop }
            $results += [pscustomobject]@{ User = $u; Removed = $true; Reason = $null }
        }
        catch {
            $results += [pscustomobject]@{ User = $u; Removed = $false; Reason = $_.Exception.Message }
        }
    }
    $results
} -ErrorAction Stop
