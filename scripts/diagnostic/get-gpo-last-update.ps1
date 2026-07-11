<#
.SYNOPSIS Timestamp of last successful GPO refresh.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Primary (locale-independent) source: the core Group Policy CSE record stores the
    # last machine-policy apply time as a split 64-bit FILETIME (EndTimeHi/EndTimeLo,
    # each a DWORD). Reassemble both halves and convert to a real DateTime. This works
    # on any OS UI language, unlike the localized gpresult text used as a fallback below.
    $stateKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Group Policy\State\Machine\Extension-List\{00000000-0000-0000-0000-000000000000}'
    $state = Get-ItemProperty -Path $stateKey -ErrorAction SilentlyContinue
    $lastApplied = $null
    if ($state -and $null -ne $state.EndTimeHi -and $null -ne $state.EndTimeLo) {
        # Registry DWORDs come back as signed Int32; mask to their unsigned 32-bit value
        # (0xFFFFFFFFL forces an Int64 mask so no sign extension leaks into the result).
        $hi = ([int64]$state.EndTimeHi) -band 0xFFFFFFFFL
        $lo = ([int64]$state.EndTimeLo) -band 0xFFFFFFFFL
        $fileTime = ($hi -shl 32) -bor $lo
        if ($fileTime -gt 0) { $lastApplied = [DateTime]::FromFileTime($fileTime) }
    }

    $raw = & gpresult.exe /r /scope:computer 2>&1

    # Fallback only if the registry record was unavailable. gpresult output is localized
    # and may not include this line (non-English OS, or no policy applied yet), so guard
    # the match: a miss degrades to $null instead of crashing on '.Matches[0]'.
    if ($null -eq $lastApplied) {
        $lastAppliedMatch = $raw | Select-String -Pattern 'Last time Group Policy was applied:\s+(.+)$' | Select-Object -First 1
        if ($lastAppliedMatch) { $lastApplied = $lastAppliedMatch.Matches[0].Groups[1].Value.Trim() }
    }

    $appliedFromMatch = $raw | Select-String -Pattern 'Group Policy was applied from:\s+(.+)$' | Select-Object -First 1
    $appliedFromServer = if ($appliedFromMatch) { $appliedFromMatch.Matches[0].Groups[1].Value.Trim() } else { $null }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        LastApplied  = $lastApplied
        AppliedFromServer = $appliedFromServer
    }
} -ErrorAction Stop
