<#
.SYNOPSIS Count + list pending Windows updates on the target.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $session  = New-Object -ComObject 'Microsoft.Update.Session'
    $searcher = $session.CreateUpdateSearcher()
    $result   = $searcher.Search('IsInstalled=0 and Type=''Software'' and IsHidden=0')

    $updates = @()
    foreach ($u in $result.Updates) {
        $updates += [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Title        = $u.Title
            Severity     = $u.MsrcSeverity
            RebootRequired = $u.RebootRequired
            KB           = ($u.KBArticleIDs -join ', ')
            SizeMB       = [math]::Round($u.MaxDownloadSize / 1MB, 1)
        }
    }
    if ($updates.Count -eq 0) {
        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Title = '(none pending)'; Severity = ''; RebootRequired = $false; KB = ''; SizeMB = 0 }
    } else {
        $updates
    }
} -ErrorAction Stop
