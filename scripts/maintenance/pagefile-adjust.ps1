<#
.SYNOPSIS Size the page file as 1x-1.5x RAM based on installed memory. Restart required.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $cs = Get-CimInstance -ClassName Win32_ComputerSystem
    $ramMB = [int]($cs.TotalPhysicalMemory / 1MB)

    # Switch off auto-managed
    if ($cs.AutomaticManagedPagefile) {
        $cs | Set-CimInstance -Property @{ AutomaticManagedPagefile = $false } -ErrorAction SilentlyContinue

        # Verify it actually took; otherwise New-CimInstance later fails confusingly
        $cs = Get-CimInstance -ClassName Win32_ComputerSystem
        if ($cs.AutomaticManagedPagefile) {
            throw 'Could not disable auto-managed pagefile; manual size not applied'
        }
    }

    # Compute 1x min, 1.5x max (common practice)
    $minMB = $ramMB
    $maxMB = [int]($ramMB * 1.5)

    # Set the pagefile via the registry PagingFiles value (REG_MULTI_SZ), applied on next boot.
    # New-CimInstance Win32_PageFileSetting fails with "Type mismatch for property InitialSize" (the
    # class's Initial/MaximumSize are uint32 and the WMI provider won't reliably create the instance
    # from PowerShell); the registry method is the standard, reliable approach and needs the
    # auto-managed flag off (disabled above) to take effect.
    $mm = 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management'
    Set-ItemProperty -Path $mm -Name 'PagingFiles' -Value @("C:\pagefile.sys $minMB $maxMB") -Type MultiString -ErrorAction Stop

    # Verify the value landed.
    $applied = (Get-ItemProperty -Path $mm -Name 'PagingFiles' -ErrorAction SilentlyContinue).PagingFiles
    $ok = @($applied) -contains "C:\pagefile.sys $minMB $maxMB"

    [pscustomobject]@{
        ComputerName    = $env:COMPUTERNAME
        RamMB           = $ramMB
        InitialSizeMB   = $minMB
        MaxSizeMB       = $maxMB
        Applied         = $ok
        RestartRequired = $true
    }
} -ErrorAction Stop
