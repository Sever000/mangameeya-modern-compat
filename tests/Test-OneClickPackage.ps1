[CmdletBinding()]
param([string]$RepositoryRoot = (Join-Path $PSScriptRoot '..'))
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw 'PowerShell 7 is required.' }
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$cmdPath=Join-Path $root 'release-template\一键安装补丁.cmd'; $psPath=Join-Path $root 'release-template\一键安装补丁.ps1'; $packPath=Join-Path $root 'scripts\New-ReleasePackage.ps1'
foreach($path in @($cmdPath,$psPath,$packPath)){if(-not(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing release file: $path"}}
$cmd=Get-Content -LiteralPath $cmdPath -Raw; $oneClick=Get-Content -LiteralPath $psPath -Raw
if($cmd -notmatch 'pwsh\.exe' -or $cmd -notmatch '一键安装补丁\.ps1'){throw 'CMD entry point does not invoke PowerShell.'}
if($cmd.Contains('C:\Users\') -or $oneClick.Contains('C:\Users\')){throw 'One-click files contain a local user path.'}
foreach($required in @('scripts\Apply-MangaMeeyaCompat.ps1','MangaMeeya7.exe','MangaMeeya.cmd','-InputDirectory','-OutputDirectory')){if($oneClick -notmatch [regex]::Escape($required)){throw "Missing behavior: $required"}}
$temp=Join-Path ([IO.Path]::GetTempPath()) ('mangameeya-release-test-'+[guid]::NewGuid().ToString('N'))
try{$result=& $packPath -Version '0.0.0-test' -OutputDirectory $temp; if(-not(Test-Path $result.ZipPath)){throw 'Release ZIP missing.'}; if(-not(Test-Path $result.HashFile)){throw 'Release hash missing.'}; $extract=Join-Path $temp 'extract'; Expand-Archive $result.ZipPath $extract; $packageRoot=Join-Path $extract $result.PackageName; foreach($requiredFile in @('一键安装补丁.cmd','一键安装补丁.ps1','scripts\Apply-MangaMeeyaCompat.ps1','scripts\MangaMeeyaPatcher.psm1','patches\supported-binaries.json','patches\tooltip-patches.json','src\launcher\MangaMeeyaLauncher.cs','使用说明.md','文件校验.sha256')){if(-not(Test-Path (Join-Path $packageRoot $requiredFile))){throw "ZIP missing: $requiredFile"}}; $forbidden=Get-ChildItem $packageRoot -Recurse -File|Where-Object{$_.Extension.ToLowerInvariant() -in @('.exe','.dll','.spi','.gif','.jpg','.png','.7z','.rar')}; if($forbidden){throw 'ZIP contains forbidden files.'}; [pscustomobject]@{Tests=10;Failures=0;PackageFiles=$result.FileCount;ZipSha256=$result.ZipSha256}}finally{if(Test-Path $temp){Remove-Item $temp -Recurse -Force}}