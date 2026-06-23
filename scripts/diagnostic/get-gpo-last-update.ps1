<#
.SYNOPSIS Timestamp of last successful GPO refresh.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $lastRunMachine = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Group Policy\State\Machine\Extension-List\{00000000-0000-0000-0000-000000000000}' -ErrorAction SilentlyContinue).EndTimeHi
    # More reliable: query the gpotrace via WMI
    $gpoInfo = Get-CimInstance -Namespace 'root\RSOP\Computer' -ClassName RSOP_PolicySetting -ErrorAction SilentlyContinue | Select-Object -First 1

    # Fallback to gpresult /r
    $raw = & gpresult.exe /r /scope:computer 2>&1
    $lastApplied = ($raw | Select-String -Pattern 'Last time Group Policy was applied:\s+(.+)$' | Select-Object -First 1).Matches[0].Groups[1].Value.Trim()

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        LastApplied  = $lastApplied
        AppliedFromServer = ($raw | Select-String -Pattern 'Group Policy was applied from:\s+(.+)$' | Select-Object -First 1).Matches[0].Groups[1].Value.Trim()
    }
} -ErrorAction Stop
