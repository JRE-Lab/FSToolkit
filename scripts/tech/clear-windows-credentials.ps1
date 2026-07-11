<#
.SYNOPSIS
  Clear cached Windows credentials for a specific user (or every real user profile) on a workstation.
.NOTES
  Fixes account lockouts and stale cred issues. Windows Credential Manager keeps its
  "Windows Credentials" as DPAPI-protected blobs inside EACH user's own profile
  (AppData\{Roaming,Local}\Microsoft\Credentials). cmdkey.exe only ever touches the vault of
  the account that runs it, so under Invoke-Command it would clear the technician/admin's own
  cached creds -- never the logged-in end user's -- and still report a count. We therefore
  resolve the target user's profile from the supplied $UserName and clear that user's store
  directly. With no $UserName supplied we clear every real (non-system) profile on the box.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    param($targetUser)

    # Translate an account name to its SID string, returning $null (not throwing) when the name
    # is unresolvable. NTAccount.Translate raises a terminating .NET exception on failure that no
    # ErrorActionPreference can trap, so contain it here and surface a clear error instead.
    function Resolve-AccountSid {
        param([string]$Account)
        try {
            return (New-Object System.Security.Principal.NTAccount($Account)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch {
            return $null
        }
    }

    function Resolve-SidName {
        param([string]$Sid)
        try {
            return (New-Object System.Security.Principal.SecurityIdentifier($Sid)).Translate([System.Security.Principal.NTAccount]).Value
        } catch {
            return $Sid
        }
    }

    # Build the set of profiles to clear. When a user is named, scope strictly to that user;
    # otherwise clear every real (non-system) user profile on the machine.
    $profiles = @()

    if ($targetUser) {
        # Prefer a domain-qualified lookup for a bare name so a local SAM account of the same
        # name cannot shadow the intended domain user (LSA resolves local-first).
        $sid = $null
        if ($targetUser -notmatch '[\\@]' -and $env:USERDOMAIN -and $env:USERDOMAIN -ne $env:COMPUTERNAME) {
            $sid = Resolve-AccountSid "$($env:USERDOMAIN)\$targetUser"
        }
        if (-not $sid) { $sid = Resolve-AccountSid $targetUser }
        if (-not $sid) {
            throw "Could not resolve user '$targetUser' to a SID on $env:COMPUTERNAME. Verify the name (try DOMAIN\username)."
        }
        $path = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction SilentlyContinue).ProfileImagePath
        if (-not $path) {
            throw "User '$targetUser' (SID $sid) has no local profile on $env:COMPUTERNAME; nothing to clear."
        }
        $profiles += [pscustomobject]@{ Who = $targetUser; Sid = $sid; Path = $path }
    } else {
        Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList' -ErrorAction SilentlyContinue |
            Where-Object { $_.PSChildName -match '^S-1-5-21-' } |
            ForEach-Object {
                $sid  = $_.PSChildName
                $path = (Get-ItemProperty -Path $_.PSPath -ErrorAction SilentlyContinue).ProfileImagePath
                if ($path -and (Test-Path $path)) {
                    $profiles += [pscustomobject]@{ Who = (Resolve-SidName $sid); Sid = $sid; Path = $path }
                }
            }
        if (-not $profiles) {
            throw "No user profiles found to clear on $env:COMPUTERNAME."
        }
    }

    $cleared   = 0
    $attempted = 0
    $skipped   = 0
    foreach ($p in $profiles) {
        $stores = @(
            "$($p.Path)\AppData\Roaming\Microsoft\Credentials",
            "$($p.Path)\AppData\Local\Microsoft\Credentials"
        )
        foreach ($store in $stores) {
            if (Test-Path $store) {
                Get-ChildItem -Path $store -Force -File -ErrorAction SilentlyContinue | ForEach-Object {
                    $attempted++
                    try {
                        Remove-Item -Path $_.FullName -Force -ErrorAction Stop
                        Write-Information "  cleared: $($_.FullName)" -InformationAction Continue
                        $cleared++
                    } catch {
                        Write-Warning "  in use, skipped: $($_.FullName)"
                        $skipped++
                    }
                }
            }
        }
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Users        = (($profiles | ForEach-Object { $_.Who }) -join ', ')
        Cleared      = $cleared
        Attempted    = $attempted
        Skipped      = $skipped
    }
} -ArgumentList $UserName -ErrorAction Stop
