[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+([-.][0-9A-Za-z.-]+)?$')][string]$Version,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\release-dist')
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw 'PowerShell 7 is required.' }
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$outputFull = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $outputFull -Force | Out-Null
$packageName = "MangaMeeya-现代兼容补丁-v$Version"
$stage = Join-Path $outputFull $packageName
$assetBaseName = "MangaMeeya-modern-compat-v$Version"
$zip = Join-Path $outputFull ($assetBaseName + '.zip')
$hashFile = $zip + '.sha256'
foreach ($item in @($stage,$zip,$hashFile)) { if (Test-Path -LiteralPath $item) { Remove-Item -LiteralPath $item -Recurse -Force } }
New-Item -ItemType Directory -Path $stage -Force | Out-Null
foreach ($directory in @('scripts','patches','src\launcher')) { New-Item -ItemType Directory -Path (Join-Path $stage $directory) -Force | Out-Null }
$copies = [ordered]@{
    'release-template\一键安装补丁.cmd' = '一键安装补丁.cmd'
    'release-template\一键安装补丁.ps1' = '一键安装补丁.ps1'
    'scripts\Apply-MangaMeeyaCompat.ps1' = 'scripts\Apply-MangaMeeyaCompat.ps1'
    'scripts\MangaMeeyaPatcher.psm1' = 'scripts\MangaMeeyaPatcher.psm1'
    'scripts\Restore-MangaMeeyaBackup.ps1' = 'scripts\Restore-MangaMeeyaBackup.ps1'
    'patches\supported-binaries.json' = 'patches\supported-binaries.json'
    'patches\tooltip-patches.json' = 'patches\tooltip-patches.json'
    'src\launcher\MangaMeeyaLauncher.cs' = 'src\launcher\MangaMeeyaLauncher.cs'
    'README.md' = '使用说明.md'
    'LICENSE' = 'LICENSE'
    'LICENSE_SCOPE.md' = 'LICENSE_SCOPE.md'
    'THIRD_PARTY_NOTICES.md' = 'THIRD_PARTY_NOTICES.md'
}
foreach ($entry in $copies.GetEnumerator()) { Copy-Item -LiteralPath (Join-Path $root $entry.Key) -Destination (Join-Path $stage $entry.Value) -Force }
[ordered]@{package='mangameeya-modern-compat';version=$Version;createdUtc=[DateTime]::UtcNow.ToString('o');sourceRepository='https://github.com/Sever000/mangameeya-modern-compat';containsMangaMeeyaBinary=$false;entryPoint='一键安装补丁.cmd'} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $stage '版本信息.json') -Encoding utf8
$manifestLines = Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName | ForEach-Object { $relative=[IO.Path]::GetRelativePath($stage,$_.FullName).Replace('\','/'); $hash=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); "$hash  $relative" }
[IO.File]::WriteAllLines((Join-Path $stage '文件校验.sha256'),$manifestLines,[Text.UTF8Encoding]::new($false))
Compress-Archive -LiteralPath $stage -DestinationPath $zip -CompressionLevel Optimal
$zipHash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($hashFile,"$zipHash  $([IO.Path]::GetFileName($zip))`n",[Text.UTF8Encoding]::new($false))
[pscustomobject]@{Version=$Version;PackageName=$packageName;AssetBaseName=$assetBaseName;ZipPath=$zip;ZipSha256=$zipHash;HashFile=$hashFile;StagingDirectory=$stage;FileCount=(Get-ChildItem $stage -Recurse -File).Count}