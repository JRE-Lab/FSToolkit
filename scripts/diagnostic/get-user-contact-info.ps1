<#
.SYNOPSIS Pull a user's email, phone, department, title, and manager from Active Directory.
.NOTES
  Uses .NET DirectoryServices so this works without the ActiveDirectory RSAT module installed.
  Falls back silently if fields are missing.
#>
param(
    # User-scoped action: $ComputerName is accepted for host compatibility but unused
    # (AD lookup needs only $UserName). Not mandatory, so CLI works without a target.
    [string]$ComputerName,
    [Parameter(Mandatory)][string]$UserName
)
$ErrorActionPreference = 'Stop'

try {
    $search = New-Object DirectoryServices.DirectorySearcher
    $search.Filter = "(&(objectClass=user)(sAMAccountName=$UserName))"
    @('displayName','mail','telephoneNumber','mobile','department','title','manager','company','physicalDeliveryOfficeName') |
        ForEach-Object { $null = $search.PropertiesToLoad.Add($_) }
    $r = $search.FindOne()
    if (-not $r) {
        Write-Warning "User $UserName not found in AD."
        return
    }
    $p = $r.Properties
    $managerCn = if ($p['manager'].Count) {
        $dn = $p['manager'][0]
        # Extract CN=... from DN
        if ($dn -match '^CN=([^,]+),') { $matches[1] } else { $dn }
    } else { $null }

    [pscustomobject]@{
        UserName    = $UserName
        DisplayName = ($p['displayname']      | Select-Object -First 1)
        Email       = ($p['mail']             | Select-Object -First 1)
        Phone       = ($p['telephonenumber']  | Select-Object -First 1)
        Mobile      = ($p['mobile']           | Select-Object -First 1)
        Title       = ($p['title']            | Select-Object -First 1)
        Department  = ($p['department']       | Select-Object -First 1)
        Company     = ($p['company']          | Select-Object -First 1)
        Office      = ($p['physicaldeliveryofficename'] | Select-Object -First 1)
        Manager     = $managerCn
    }
}
catch {
    Write-Error "AD lookup failed for ${UserName}: $($_.Exception.Message)"
}
