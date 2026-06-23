<#
.SYNOPSIS List AD group memberships for a user.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [Parameter(Mandatory)][string]$UserName
)
$ErrorActionPreference = 'Stop'

Import-Module ActiveDirectory -ErrorAction Stop

$user = Get-ADUser -Identity $UserName -Properties MemberOf -ErrorAction Stop
$groups = $user.MemberOf | ForEach-Object {
    $g = Get-ADGroup -Identity $_ -Properties Description -ErrorAction SilentlyContinue
    [pscustomobject]@{
        UserName    = $UserName
        GroupName   = $g.Name
        GroupScope  = $g.GroupScope.ToString()
        Description = $g.Description
    }
}
$groups | Sort-Object GroupName
