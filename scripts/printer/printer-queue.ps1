<#
.SYNOPSIS List currently queued print jobs on the target.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Get-Printer | ForEach-Object {
        $jobs = Get-PrintJob -PrinterName $_.Name -ErrorAction SilentlyContinue
        foreach ($j in $jobs) {
            [pscustomobject]@{
                ComputerName = $env:COMPUTERNAME
                Printer      = $_.Name
                JobId        = $j.Id
                Document     = $j.DocumentName
                User         = $j.UserName
                Status       = $j.JobStatus -join ','
                PagesPrinted = $j.PagesPrinted
                SubmittedAt  = $j.SubmittedTime
            }
        }
    }
} -ErrorAction Stop
