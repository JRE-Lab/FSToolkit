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

# Loopback safety: the orchestrator's NormalizeTarget collapses every local-machine identifier
# ('.', 'localhost', '127.0.0.1', '::1', short hostname, FQDN, own IPs) to the literal '.', so a
# local target arrives here as '.'. Building "\\.\c$" yields a Win32 device-namespace path (not an
# SMB admin share); Test-Path returns $false and the action fails 100% of the time locally. For a
# local target, resolve to the local filesystem path (C:\) instead of the \\<host>\c$ share.
$localNames = @('.', 'localhost', '127.0.0.1', '::1', $env:COMPUTERNAME)
try { $localNames += [System.Net.Dns]::GetHostName() } catch { }
$isLocal = $localNames -contains $ComputerName

$rel = $SubPath.TrimStart('\','/')

if ($isLocal) {
    $path = if ($rel) { Join-Path 'C:\' $rel } else { 'C:\' }
} else {
    $path = if ($rel) { "\\$ComputerName\c`$\$rel" } else { "\\$ComputerName\c`$" }
}

if (-not (Test-Path -LiteralPath $path)) {
    throw "Path not found: $path"
}

$items = if ($Recurse) {
    Get-ChildItem -LiteralPath $path -Recurse -Force -ErrorAction SilentlyContinue
} else {
    Get-ChildItem -LiteralPath $path -Force -ErrorAction SilentlyContinue
}

$items | Select-Object -First $MaxRows @{n='ComputerName';e={$ComputerName}},
    FullName,
    @{n='Type';e={ if ($_.PSIsContainer) { 'Folder' } else { 'File' } }},
    @{n='SizeMB';e={ if ($_.PSIsContainer) { $null } else { [math]::Round($_.Length/1MB, 2) } }},
    LastWriteTime
