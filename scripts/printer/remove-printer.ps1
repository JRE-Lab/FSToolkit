<#
.SYNOPSIS Remove one or more installed printers from the target.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$PrinterNames
)
$ErrorActionPreference = 'Stop'

$names = $PrinterNames -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }

Invoke-Command -ComputerName $ComputerName -ArgumentList (,$names) -ScriptBlock {
    param($list)
    $results = @()
    foreach ($n in $list) {
        try {
            Remove-Printer -Name $n -ErrorAction Stop
            $results += [pscustomobject]@{ Printer = $n; Removed = $true; Error = $null }
        }
        catch {
            $results += [pscustomobject]@{ Printer = $n; Removed = $false; Error = $_.Exception.Message }
        }
    }
    $results
} -ErrorAction Stop
