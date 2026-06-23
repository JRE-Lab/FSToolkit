<#
.SYNOPSIS Pull the most recent critical/error events from System + Application, and offer to open Event Viewer.
.NOTES Returns structured rows for the Table. Far more useful than just launching eventvwr.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [int]$MaxEvents = 40,
    [int]$Hours = 24
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $MaxEvents, $Hours -ScriptBlock {
    param($MaxEvents, $Hours)
    $since = (Get-Date).AddHours(-$Hours)
    $filter = @{ LogName = 'System','Application'; Level = 1,2; StartTime = $since }  # 1=Critical, 2=Error
    try {
        Get-WinEvent -FilterHashtable $filter -MaxEvents $MaxEvents -ErrorAction Stop |
            Sort-Object TimeCreated -Descending | ForEach-Object {
                [pscustomobject]@{
                    ComputerName = $env:COMPUTERNAME
                    Time         = $_.TimeCreated.ToString('MM-dd HH:mm:ss')
                    Level        = switch ($_.Level) { 1 {'Critical'} 2 {'Error'} default {"$($_.Level)"} }
                    Log          = $_.LogName
                    Source       = $_.ProviderName
                    EventId      = $_.Id
                    Message      = ($_.Message -split "`n")[0].Trim()
                }
            }
    } catch {
        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Time=''; Level='Info'; Log=''; Source='FSToolkit'; EventId=0; Message="No critical/error events in the last $Hours h (or log access denied)." }
    }
} -ErrorAction Stop
