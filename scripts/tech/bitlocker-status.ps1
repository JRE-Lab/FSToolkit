<#
.SYNOPSIS Report BitLocker state for every fixed volume, including protector types and whether a recovery key exists.
.NOTES The recovery-key column is the one techs actually need ("is this machine recoverable?").
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $tpm = $null
    try { $tpm = (Get-Tpm -ErrorAction SilentlyContinue) } catch {}
    Get-BitLockerVolume -ErrorAction SilentlyContinue | ForEach-Object {
        $protTypes = ($_.KeyProtector | ForEach-Object { $_.KeyProtectorType.ToString() }) -join ', '
        $hasRecovery = [bool]($_.KeyProtector | Where-Object { $_.KeyProtectorType -eq 'RecoveryPassword' })
        $recoveryIds = ($_.KeyProtector | Where-Object { $_.KeyProtectorType -eq 'RecoveryPassword' } | ForEach-Object { $_.KeyProtectorId }) -join ', '
        [pscustomobject]@{
            ComputerName     = $env:COMPUTERNAME
            MountPoint       = $_.MountPoint
            VolumeStatus     = $_.VolumeStatus.ToString()
            ProtectionStatus = $_.ProtectionStatus.ToString()
            EncryptionMethod = $_.EncryptionMethod.ToString()
            PercentEncrypted = $_.EncryptionPercentage
            Protectors       = $protTypes
            HasRecoveryKey   = $hasRecovery
            RecoveryKeyId    = $recoveryIds
            AutoUnlock       = [bool]$_.AutoUnlockEnabled
            TpmPresent       = if ($tpm) { [bool]$tpm.TpmPresent } else { $null }
            TpmReady         = if ($tpm) { [bool]$tpm.TpmReady } else { $null }
        }
    }
} -ErrorAction Stop
