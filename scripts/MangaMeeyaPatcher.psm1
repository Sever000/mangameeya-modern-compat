Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-FileSha256 {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$LiteralPath)
    return (Get-FileHash -LiteralPath $LiteralPath -Algorithm SHA256).Hash.ToUpperInvariant()
}

function Get-SupportedBinary {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$LiteralPath,
        [Parameter(Mandatory)][string]$SupportedBinariesPath
    )
    $hash = Get-FileSha256 -LiteralPath $LiteralPath
    $database = Get-Content -LiteralPath $SupportedBinariesPath -Raw -Encoding utf8 | ConvertFrom-Json
    $match = @($database.files | Where-Object { $_.sha256 -eq $hash })
    if ($match.Count -ne 1) {
        throw "Unsupported MangaMeeya executable SHA-256: $hash"
    }
    return $match[0]
}

function Invoke-BoundedUtf8Patches {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$InputPath,
        [Parameter(Mandatory)][string]$OutputPath,
        [Parameter(Mandatory)][string]$RulesPath
    )
    $bytes = [IO.File]::ReadAllBytes($InputPath)
    $rules = @(Get-Content -LiteralPath $RulesPath -Raw -Encoding utf8 | ConvertFrom-Json)
    $utf8 = [Text.UTF8Encoding]::new($false, $true)
    $ascii = [Text.Encoding]::ASCII

    foreach ($rule in $rules) {
        $offset = [Convert]::ToInt64(([string]$rule.offset).Substring(2), 16)
        $capacity = [int]$rule.capacity
        if ($offset -lt 0 -or $capacity -le 0 -or $offset + $capacity -gt $bytes.LongLength) {
            throw "Patch range is outside the input file: $($rule.offset) capacity=$capacity"
        }
        $expected = $ascii.GetBytes([string]$rule.original)
        $current = [byte[]]::new($capacity)
        [Array]::Copy($bytes, $offset, $current, 0, $capacity)
        $currentText = $ascii.GetString($current).TrimEnd(' ')
        if ($currentText -cne [string]$rule.original) {
            throw "Original bytes do not match at $($rule.offset): expected '$($rule.original)', found '$currentText'"
        }
        $replacement = $utf8.GetBytes([string]$rule.translation)
        if ($replacement.Length -gt $capacity) {
            throw "UTF-8 replacement exceeds slot capacity at $($rule.offset)"
        }
        for ($i = 0; $i -lt $capacity; $i++) { $bytes[$offset + $i] = 0x20 }
        [Array]::Copy($replacement, 0, $bytes, $offset, $replacement.Length)
    }

    $parent = Split-Path -Parent $OutputPath
    if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
    [IO.File]::WriteAllBytes($OutputPath, $bytes)
    return [pscustomobject]@{
        RuleCount = $rules.Count
        OutputSha256 = Get-FileSha256 -LiteralPath $OutputPath
    }
}

function Find-DotNetCsc {
    [CmdletBinding()]
    param()
    $candidates = @(
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    throw '.NET Framework C# compiler was not found.'
}

function Invoke-LauncherCompiler {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$SourcePath,
        [Parameter(Mandatory)][string]$OutputPath
    )
    $resolvedSource = (Resolve-Path -LiteralPath $SourcePath).Path
    $outputFull = [IO.Path]::GetFullPath($OutputPath)
    $parent = Split-Path -Parent $outputFull
    if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = Find-DotNetCsc
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    foreach ($argument in @('/nologo','/target:winexe','/platform:x86','/optimize+',('/out:' + $outputFull),$resolvedSource)) {
        [void]$startInfo.ArgumentList.Add($argument)
    }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    if (-not $process.Start()) { throw 'Failed to start the .NET Framework C# compiler.' }
    $stdout = $process.StandardOutput.ReadToEnd()
    $stderr = $process.StandardError.ReadToEnd()
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) {
        $details = ($stdout + [Environment]::NewLine + $stderr).Trim()
        throw "csc.exe failed with exit code $($process.ExitCode): $details"
    }
    if (-not (Test-Path -LiteralPath $outputFull -PathType Leaf)) {
        throw "Compiler reported success but did not create: $outputFull"
    }
    return [pscustomobject]@{
        OutputPath = $outputFull
        OutputSha256 = Get-FileSha256 -LiteralPath $outputFull
    }
}

Export-ModuleMember -Function Get-FileSha256, Get-SupportedBinary, Invoke-BoundedUtf8Patches, Find-DotNetCsc, Invoke-LauncherCompiler
