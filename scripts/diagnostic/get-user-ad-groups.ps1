<#
.SYNOPSIS List AD group memberships for a user.
#>
param(
    [string]$ComputerName,
    [Parameter(Mandatory)][string]$UserName
)
$ErrorActionPreference = 'Stop'

Import-Module ActiveDirectory -ErrorAction Stop

$user = Get-ADUser -Identity $UserName -Properties MemberOf, primaryGroupID, SID -ErrorAction Stop

$groups = [System.Collections.Generic.List[object]]::new()

# The user's primary group (default "Domain Users", primaryGroupID 513) is stored
# via the primaryGroupID attribute, NOT as a memberOf back-link, so it never appears
# in $user.MemberOf. Resolve it explicitly from the primary group RID + domain SID,
# otherwise it is silently omitted (and any deliberately primaryGroupID-scoped
# membership would be invisible to the technician).
try {
    $userSid   = $user.SID.Value
    $domainSid = $userSid.Substring(0, $userSid.LastIndexOf('-'))
    $pgSid     = "$domainSid-$($user.primaryGroupID)"
    $pg        = Get-ADGroup -Identity $pgSid -Properties Description -ErrorAction Stop
    $groups.Add([pscustomobject]@{
        UserName    = $UserName
        GroupName   = $pg.Name
        GroupScope  = $pg.GroupScope.ToString()
        Description = $pg.Description
    })
}
catch {
    # Primary group could not be resolved; continue with the MemberOf listing
    # rather than aborting the whole action.
}

foreach ($dn in $user.MemberOf) {
    $g = Get-ADGroup -Identity $dn -Properties Description -ErrorAction SilentlyContinue
    if ($null -eq $g) {
        # Membership DN could not be resolved (e.g. foreign/orphaned SID).
        # Emit a null-safe entry using the raw DN so one bad membership
        # does not abort the entire listing.
        $groups.Add([pscustomobject]@{
            UserName    = $UserName
            GroupName   = $dn
            GroupScope  = $null
            Description = $null
        })
    }
    else {
        $groups.Add([pscustomobject]@{
            UserName    = $UserName
            GroupName   = $g.Name
            GroupScope  = $g.GroupScope.ToString()
            Description = $g.Description
        })
    }
}

$groups | Sort-Object GroupName
