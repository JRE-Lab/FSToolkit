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
        $profile = Get-CimInstance -ClassName Win32_UserProfile |
                   Where-Object { $_.LocalPath -eq "C:\Users\$u" }
        if (-not $profile) {
            Write-Warning "No profile found for $u"
            $results += [pscustomobject]@{ User = $u; Removed = $false; Reason = 'Not found' }
            continue
        }
        try {
            Write-Information "Removing profile for $u ..." -InformationAction Continue
            $profile | Remove-CimInstance -ErrorAction Stop
            $results += [pscustomobject]@{ User = $u; Removed = $true; Reason = $null }
        }
        catch {
            $results += [pscustomobject]@{ User = $u; Removed = $false; Reason = $_.Exception.Message }
        }
    }
    $results
} -ErrorAction Stop
