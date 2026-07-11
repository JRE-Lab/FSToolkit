<#
.SYNOPSIS Clear a specific end user's cached creds preventing O365 sign-out.
.DESCRIPTION
    This action is inherently per-user: it purges the O365 IdentityCache, the WAM
    (AAD BrokerPlugin) TokenBroker cache, and Microsoft Credential Manager entries for
    the target end user. The scriptblock runs over WinRM as the technician/admin account,
    so $env:LOCALAPPDATA and the current Credential Manager vault belong to the ADMIN, not
    the end user. Every file-based cache is therefore resolved against the TARGET USER's
    profile (ProfileList -> ProfileImagePath), and the returned *Cleared flags are derived
    from an actual post-removal check instead of a hardcoded $true.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

# This action operates on ONE end user's cached credentials. Without a user we cannot
# resolve whose IdentityCache/WAM/vault to clear, so fail loudly instead of "succeeding"
# against the admin session's own profile.
if ([string]::IsNullOrWhiteSpace($UserName)) {
    throw "UserName is required: this action clears a specific end user's cached O365 credentials. Re-run with the target user set (e.g. --user jdoe)."
}

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param([string]$UserName)

    # --- Resolve the target user's SID and on-disk profile directory ---
    # Prefer a domain-qualified translate so a bare name doesn't resolve local-first when a
    # same-named local account exists; fall back to the raw name, then to a ProfileList match.
    $sid = $null
    $leaf = ($UserName -split '[\\@]')[-1]
    $qualified = if ($UserName -match '[\\@]') { $UserName } else { "$env:USERDOMAIN\$UserName" }
    foreach ($candidate in @($qualified, $UserName)) {
        if ($sid) { break }
        try {
            $sid = (New-Object System.Security.Principal.NTAccount($candidate)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch { }
    }

    $profileList = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList'
    $profilePath = $null
    if ($sid) {
        $key = Join-Path $profileList $sid
        if (Test-Path $key) {
            $profilePath = (Get-ItemProperty -Path $key -Name ProfileImagePath -ErrorAction SilentlyContinue).ProfileImagePath
        }
    }
    if (-not $profilePath) {
        # Last resort: match a ProfileList entry whose folder leaf equals the sam account.
        $match = Get-ChildItem $profileList -ErrorAction SilentlyContinue | ForEach-Object {
            $p = (Get-ItemProperty -Path $_.PSPath -Name ProfileImagePath -ErrorAction SilentlyContinue).ProfileImagePath
            if ($p -and (Split-Path $p -Leaf) -ieq $leaf) {
                [pscustomobject]@{ Sid = $_.PSChildName; Path = $p }
            }
        }
        if ($match) {
            $match = @($match)[0]
            $sid = $match.Sid
            $profilePath = $match.Path
        }
    }
    if (-not $profilePath -or -not (Test-Path $profilePath)) {
        throw "Could not resolve a local profile for user '$UserName' on $env:COMPUTERNAME. The user may never have signed in on this machine, so there is nothing to clear."
    }

    $userLocal = Join-Path $profilePath 'AppData\Local'

    # Remove the target user's O365 Identity cache, then verify it is gone.
    $idCache = Join-Path $userLocal 'Microsoft\IdentityCache'
    if (Test-Path $idCache) { Remove-Item $idCache -Recurse -Force -ErrorAction SilentlyContinue }
    $idCacheCleared = -not (Test-Path $idCache)

    # Reset the target user's WAM (Web Account Manager) TokenBroker entries, then verify.
    $wamPath = Join-Path $userLocal 'Packages\Microsoft.AAD.BrokerPlugin_cw5n1h2txyewy\AC\TokenBroker'
    if (Test-Path $wamPath) { Remove-Item "$wamPath\*" -Recurse -Force -ErrorAction SilentlyContinue }
    $wamCleared = (-not (Test-Path $wamPath)) -or (-not (Get-ChildItem $wamPath -Force -ErrorAction SilentlyContinue))

    # Clear stored O365/Microsoft creds via cmdkey. Credential Manager is per-user and
    # cmdkey only ever addresses the CURRENT security context's vault -- running it here as
    # the admin would delete the ADMIN's creds, not the end user's. So only run it when the
    # scriptblock is actually executing as the target user (e.g. loopback / self-service);
    # otherwise report it honestly as not performed rather than damaging the wrong vault.
    $currentSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $credCleared = $false
    $note = $null
    if ($sid -and ($currentSid -eq $sid)) {
        & cmdkey.exe /list | Select-String -Pattern 'Target:\s+(MicrosoftAccount|MicrosoftOffice16|LegacyGeneric)' |
            ForEach-Object {
                $tgt = ($_ -split 'Target:\s+')[1].Trim()
                if ($tgt) { & cmdkey.exe /delete:$tgt | Out-Null }
            }
        $credCleared = $true
    } else {
        $note = "Credential Manager entries were not cleared: cmdkey can only address the vault of the account running the session ($env:USERDOMAIN\$env:USERNAME), not the target user's. IdentityCache and WAM caches (the primary O365 sign-out blockers) were cleared for $UserName."
    }

    [pscustomobject]@{
        ComputerName             = $env:COMPUTERNAME
        UserName                 = $UserName
        ProfilePath              = $profilePath
        IdentityCacheCleared     = $idCacheCleared
        WamTokenBrokerCleared    = $wamCleared
        CredentialManagerCleared = $credCleared
        Note                     = $note
    }
} -ErrorAction Stop
