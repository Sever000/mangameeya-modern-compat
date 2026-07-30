[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$InputDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw 'PowerShell 7 is required.' }
Import-Module (Join-Path $PSScriptRoot 'MangaMeeyaPatcher.psm1') -Force

$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$inputRoot = (Resolve-Path -LiteralPath $InputDirectory).Path
$outputFull = [IO.Path]::GetFullPath($OutputDirectory)
if ($outputFull.StartsWith($inputRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'OutputDirectory must not be inside InputDirectory.'
}
if (Test-Path -LiteralPath $outputFull) { throw "OutputDirectory already exists: $outputFull" }

$inputExeAtRoot = Join-Path $inputRoot 'MangaMeeya7.exe'
$inputExeInApp = Join-Path $inputRoot 'app\MangaMeeya7.exe'
if (Test-Path -LiteralPath $inputExeInApp) {
    $layout = 'package'
    $inputExe = $inputExeInApp
} elseif (Test-Path -LiteralPath $inputExeAtRoot) {
    $layout = 'application'
    $inputExe = $inputExeAtRoot
} else {
    throw 'MangaMeeya7.exe was not found at the input root or input\app.'
}

$supportedPath = Join-Path $repositoryRoot 'patches\supported-binaries.json'
$rulesPath = Join-Path $repositoryRoot 'patches\tooltip-patches.json'
$supported = Get-SupportedBinary -LiteralPath $inputExe -SupportedBinariesPath $supportedPath

New-Item -ItemType Directory -Path $outputFull -Force | Out-Null
try {
    if ($layout -eq 'package') {
        Get-ChildItem -LiteralPath $inputRoot -Force | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $outputFull -Recurse -Force
        }
    } else {
        $appDirectory = Join-Path $outputFull 'app'
        New-Item -ItemType Directory -Path $appDirectory -Force | Out-Null
        Get-ChildItem -LiteralPath $inputRoot -Force | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $appDirectory -Recurse -Force
        }
    }

    $outputExe = Join-Path $outputFull 'app\MangaMeeya7.exe'
    $patchResult = Invoke-BoundedUtf8Patches -InputPath $inputExe -OutputPath $outputExe -RulesPath $rulesPath
    if ($patchResult.OutputSha256 -ne [string]$supported.patchedSha256) {
        throw "Patched output hash mismatch. Expected $($supported.patchedSha256), got $($patchResult.OutputSha256)"
    }

    $launcherPath = Join-Path $outputFull 'MangaMeeyaLauncher.exe'
    $launcherSource = Join-Path $repositoryRoot 'src\launcher\MangaMeeyaLauncher.cs'
    $launcherResult = Invoke-LauncherCompiler -SourcePath $launcherSource -OutputPath $launcherPath
    Set-Content -LiteralPath (Join-Path $outputFull 'MangaMeeya.cmd') -Value @('@echo off', '"%~dp0MangaMeeyaLauncher.exe" %*') -Encoding ascii

    $manifest = [ordered]@{
        schemaVersion = 1
        createdUtc = [DateTime]::UtcNow.ToString('o')
        supportedInput = [string]$supported.name
        inputSha256 = [string]$supported.sha256
        patchedExeSha256 = $patchResult.OutputSha256
        launcherSha256 = $launcherResult.OutputSha256
        patchRuleCount = $patchResult.RuleCount
        repositoryRulesSha256 = Get-FileSha256 -LiteralPath $rulesPath
    }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $outputFull 'compat-manifest.json') -Encoding utf8
    Set-Content -LiteralPath (Join-Path $outputFull '.mangameeya-compat-output') -Value 'mangameeya-modern-compat' -Encoding ascii
    $manifest | ConvertTo-Json -Depth 5
} catch {
    if (Test-Path -LiteralPath $outputFull) { Remove-Item -LiteralPath $outputFull -Recurse -Force }
    throw
}
