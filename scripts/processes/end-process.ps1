<#
.SYNOPSIS Stop one or more processes by name on the target.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$ProcessNames
)
$ErrorActionPreference = 'Stop'

$names = $ProcessNames -split ',' | ForEach-Object { $_.Trim().TrimEnd('.exe') } | Where-Object { $_ }

Invoke-Command -ComputerName $ComputerName -ArgumentList (,$names) -ScriptBlock {
    param($list)
    $killed = @()
    foreach ($n in $list) {
        $procs = Get-Process -Name $n -ErrorAction SilentlyContinue
        foreach ($p in $procs) {
            try {
                Stop-Process -Id $p.Id -Force -ErrorAction Stop
                $killed += [pscustomobject]@{ Name = $p.Name; Pid = $p.Id; Stopped = $true }
            } catch {
                $killed += [pscustomobject]@{ Name = $p.Name; Pid = $p.Id; Stopped = $false; Error = $_.Exception.Message }
            }
        }
    }
    if ($killed.Count -eq 0) {
        Write-Warning 'No matching processes found.'
    }
    $killed
} -ErrorAction Stop
