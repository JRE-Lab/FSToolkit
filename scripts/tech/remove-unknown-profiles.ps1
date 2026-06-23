<#
.SYNOPSIS Remove profile directories whose SID cannot be translated — orphans left by AD changes.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $plist = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList'
    $removed = 0

    Get-ChildItem $plist -ErrorAction SilentlyContinue | ForEach-Object {
        $sid = $_.PSChildName
        $profilePath = (Get-ItemProperty $_.PsPath).ProfileImagePath

        try {
            $null = (New-Object System.Security.Principal.SecurityIdentifier($sid)).Translate([System.Security.Principal.NTAccount])
        }
        catch {
            Write-Information "Orphan SID $sid -> removing profile $profilePath" -InformationAction Continue
            if ($profilePath -and (Test-Path $profilePath) -and $profilePath -like 'C:\Users\*') {
                Remove-Item -Path $profilePath -Recurse -Force -ErrorAction SilentlyContinue
            }
            Remove-Item -Path $_.PsPath -Recurse -Force -ErrorAction SilentlyContinue
            $removed++
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; OrphanProfilesRemoved = $removed }
} -ErrorAction Stop
