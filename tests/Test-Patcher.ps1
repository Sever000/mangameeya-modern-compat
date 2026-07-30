[CmdletBinding()]
param([string]$RepositoryRoot = (Join-Path $PSScriptRoot '..'))
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw 'PowerShell 7 is required.' }
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
Import-Module (Join-Path $root 'scripts\MangaMeeyaPatcher.psm1') -Force
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('mangameeya-patcher-test-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
try {
    $rules = @(
        [ordered]@{ offset='0x20'; capacity=18; original='Foldertree sidebar'; translation='文件夹树侧栏' },
        [ordered]@{ offset='0x50'; capacity=12; original='Show info'; translation='显示信息' }
    )
    $rulesPath = Join-Path $tempRoot 'rules.json'
    $rules | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $rulesPath -Encoding utf8
    $inputPath = Join-Path $tempRoot 'fixture.bin'
    $outputPath = Join-Path $tempRoot 'patched.bin'
    $bytes = [byte[]]::new(256)
    for ($i=0; $i -lt $bytes.Length; $i++) { $bytes[$i] = 0xCC }
    $ascii = [Text.Encoding]::ASCII
    [Array]::Copy($ascii.GetBytes('Foldertree sidebar'), 0, $bytes, 0x20, 18)
    [Array]::Copy($ascii.GetBytes('Show info'), 0, $bytes, 0x50, 9)
    for ($i=9; $i -lt 12; $i++) { $bytes[0x50+$i] = 0x20 }
    [IO.File]::WriteAllBytes($inputPath, $bytes)

    $beforeHash = Get-FileSha256 -LiteralPath $inputPath
    $result = Invoke-BoundedUtf8Patches -InputPath $inputPath -OutputPath $outputPath -RulesPath $rulesPath
    $afterInputHash = Get-FileSha256 -LiteralPath $inputPath
    if ($beforeHash -ne $afterInputHash) { throw 'Input fixture was modified.' }
    if ($result.RuleCount -ne 2) { throw 'Unexpected rule count.' }
    $patched = [IO.File]::ReadAllBytes($outputPath)
    $utf8 = [Text.UTF8Encoding]::new($false, $true)
    $slot1 = [byte[]]::new(18); [Array]::Copy($patched,0x20,$slot1,0,18)
    $slot2 = [byte[]]::new(12); [Array]::Copy($patched,0x50,$slot2,0,12)
    if ($utf8.GetString($slot1).TrimEnd(' ') -cne '文件夹树侧栏') { throw 'First UTF-8 patch mismatch.' }
    if ($utf8.GetString($slot2).TrimEnd(' ') -cne '显示信息') { throw 'Second UTF-8 patch mismatch.' }
    if ($patched[0x10] -ne 0xCC -or $patched[0x70] -ne 0xCC) { throw 'Bytes outside patch slots changed.' }

    $badRules = @([ordered]@{ offset='0x20'; capacity=18; original='Different original'; translation='测试' })
    $badRulesPath = Join-Path $tempRoot 'bad-rules.json'
    $badRules | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $badRulesPath -Encoding utf8
    $rejected = $false
    try { Invoke-BoundedUtf8Patches -InputPath $inputPath -OutputPath (Join-Path $tempRoot 'bad.bin') -RulesPath $badRulesPath | Out-Null }
    catch { $rejected = $true }
    if (-not $rejected) { throw 'Original-byte mismatch was not rejected.' }

    $databasePath = Join-Path $tempRoot 'supported.json'
    [ordered]@{ schemaVersion=1; files=@() } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $databasePath -Encoding utf8
    $unknownRejected = $false
    try { Get-SupportedBinary -LiteralPath $inputPath -SupportedBinariesPath $databasePath | Out-Null }
    catch { $unknownRejected = $true }
    if (-not $unknownRejected) { throw 'Unknown hash was not rejected.' }

    [pscustomobject]@{ Tests=6; Failures=0; OutputSha256=$result.OutputSha256 }
} finally {
    if (Test-Path -LiteralPath $tempRoot) { Remove-Item -LiteralPath $tempRoot -Recurse -Force }
}
