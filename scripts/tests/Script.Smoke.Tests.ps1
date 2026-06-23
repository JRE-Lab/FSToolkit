<#
.SYNOPSIS Pester tests that parse every shipped PS1 and check its parameter block.
.NOTES Run from the solution root:  Invoke-Pester .\scripts\tests\Script.Smoke.Tests.ps1
#>
BeforeDiscovery {
    $scriptsRoot = Join-Path $PSScriptRoot '..'
    $script:AllScripts = Get-ChildItem -Path $scriptsRoot -Recurse -Filter '*.ps1' |
        Where-Object { $_.FullName -notmatch '\\tests\\' }
    $script:AllScriptsCount = $script:AllScripts.Count
}

Describe 'PowerShell script smoke checks' {
    It 'finds at least 80 action scripts' -ForEach @{ Count = $script:AllScriptsCount } {
        $Count | Should -BeGreaterThan 80
    }

    Context 'Syntax and parameter-block parse' -ForEach @($script:AllScripts | ForEach-Object { @{ Script = $_ } }) {
        It "<Script.Name> parses without errors" {
            $tokens = $null
            $errors = $null
            [System.Management.Automation.Language.Parser]::ParseFile($Script.FullName, [ref]$tokens, [ref]$errors)
            $errors | Should -BeNullOrEmpty
        }

        It "<Script.Name> declares a ComputerName parameter" {
            $ast = [System.Management.Automation.Language.Parser]::ParseFile($Script.FullName, [ref]$null, [ref]$null)
            $paramBlock = $ast.Find({ $args[0] -is [System.Management.Automation.Language.ParamBlockAst] }, $false)
            $paramBlock | Should -Not -BeNullOrEmpty
            $names = $paramBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath }
            # Allow a few utility scripts that don't need a target (SNMP printer reboot, AD lookups)
            $allowedNoTarget = @('reboot-network-printer', 'get-user-contact-info', 'get-user-ad-groups')
            $base = [IO.Path]::GetFileNameWithoutExtension($Script.Name)
            if ($allowedNoTarget -notcontains $base) {
                $names | Should -Contain 'ComputerName'
            }
        }
    }
}
