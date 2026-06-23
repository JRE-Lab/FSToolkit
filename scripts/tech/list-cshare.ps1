<#
.SYNOPSIS
  List the contents of \\<target>\c$\<subPath>. Fast directory inspection over SMB.
.DESCRIPTION
  Handy for "is that file on their machine?" checks without opening Explorer. Uses SMB (445),
  not WinRM, so works on targets where PSRemoting is broken as long as the admin share is accessible.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [string] $SubPath = '\',
    [switch] $Recurse,
    [int] $MaxRows = 500
)

$ErrorActionPreference = 'Stop'

$rel = $SubPath.TrimStart('\','/')
$unc = if ($rel) { "\\$ComputerName\c`$\$rel" } else { "\\$ComputerName\c`$" }

if (-not (Test-Path -LiteralPath $unc)) {
    throw "Admin share path not found: $unc"
}

$items = if ($Recurse) {
    Get-ChildItem -LiteralPath $unc -Recurse -Force -ErrorAction SilentlyContinue
} else {
    Get-ChildItem -LiteralPath $unc -Force -ErrorAction SilentlyContinue
}

$items | Select-Object -First $MaxRows @{n='ComputerName';e={$ComputerName}},
    FullName,
    @{n='Type';e={ if ($_.PSIsContainer) { 'Folder' } else { 'File' } }},
    @{n='SizeMB';e={ if ($_.PSIsContainer) { $null } else { [math]::Round($_.Length/1MB, 2) } }},
    LastWriteTime
