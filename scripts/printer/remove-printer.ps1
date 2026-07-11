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

    # Surface real failure: if ANY targeted printer was not removed (partial OR total failure),
    # throw so ScriptAction marks the action Failed. Reporting overall Success while a printer the
    # technician asked to remove is still installed is a misleading false-success; the framework
    # derives success solely from "the script did not throw", so throwing is the only failure lever.
    $removed = @($results | Where-Object { $_.Removed }).Count
    if ($removed -lt $list.Count -or $list.Count -eq 0) {
        $failed = @($results | Where-Object { -not $_.Removed } | ForEach-Object { "$($_.Printer): $(if ($_.Error) { $_.Error } else { 'not removed' })" }) -join '; '
        if (-not $failed) { $failed = 'no matching printers were removed' }
        if ($removed -eq 0) {
            throw "Remove-Printer failed for all $($list.Count) targeted printer(s): $failed"
        }
        else {
            throw "Remove-Printer partially failed: removed $removed of $($list.Count) printer(s); still installed: $failed"
        }
    }
} -ErrorAction Stop
