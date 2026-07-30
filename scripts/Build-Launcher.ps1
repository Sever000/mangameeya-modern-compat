[CmdletBinding()]
param(
    [string]$SourcePath = (Join-Path $PSScriptRoot '..\src\launcher\MangaMeeyaLauncher.cs'),
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\artifacts\MangaMeeyaLauncher.exe')
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw 'PowerShell 7 is required.' }
Import-Module (Join-Path $PSScriptRoot 'MangaMeeyaPatcher.psm1') -Force
$result = Invoke-LauncherCompiler -SourcePath $SourcePath -OutputPath $OutputPath
Get-FileHash -LiteralPath $result.OutputPath -Algorithm SHA256
