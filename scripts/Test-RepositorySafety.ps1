[CmdletBinding()]
param([string]$RepositoryRoot = (Join-Path $PSScriptRoot '..'))
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw 'PowerShell 7 is required.' }
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$forbiddenExtensions = @('.exe','.dll','.spi','.res','.obj','.pdb','.zip','.7z','.rar','.lzh','.gif','.jpg','.jpeg','.png','.webp','.avif','.heic','.pdf','.cbz','.cbr')
$forbiddenNames = @('MangaMeeya.ini')
$failures = [Collections.Generic.List[string]]::new()

$files = @(Get-ChildItem -LiteralPath $root -Recurse -Force -File | Where-Object {
    $_.FullName -notmatch '[\\/]\.git[\\/]' -and
    $_.FullName -notmatch '[\\/]release-dist[\\/]' -and
    $_.FullName -notmatch '[\\/]artifacts[\\/]' -and
    $_.FullName -ne $PSCommandPath
})
foreach ($file in $files) {
    if ($forbiddenExtensions -contains $file.Extension.ToLowerInvariant()) {
        $failures.Add("Forbidden file type: $($file.FullName)")
    }
    if ($forbiddenNames -contains $file.Name) {
        $failures.Add("Forbidden user/config file: $($file.FullName)")
    }
    if ($file.Length -gt 2MB) {
        $failures.Add("Unexpected large file: $($file.FullName) ($($file.Length) bytes)")
    }
}

$textExtensions = @('.cs','.ps1','.psm1','.json','.md','.yml','.yaml','.txt','.gitignore')
$localPathPatterns = @(
    'C:\\tools\\MangaMeeya',
    'C:\\Users\\asus',
    'GIF动图2090',
    'codex-clipboard'
)
$secretPatterns = @(
    'ghp_[A-Za-z0-9]{20,}',
    'github_pat_[A-Za-z0-9_]{20,}',
    'AKIA[0-9A-Z]{16}',
    '-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----'
)
foreach ($file in $files | Where-Object { $textExtensions -contains $_.Extension.ToLowerInvariant() -or $_.Name -eq '.gitignore' }) {
    $content = Get-Content -LiteralPath $file.FullName -Raw -ErrorAction Stop
    foreach ($pattern in $localPathPatterns) {
        if ($content -match $pattern) { $failures.Add("Local path or fixture reference in $($file.FullName): $pattern") }
    }
    foreach ($pattern in $secretPatterns) {
        if ($content -match $pattern) { $failures.Add("Possible credential in $($file.FullName): $pattern") }
    }
}

if ($failures.Count) {
    $failures | ForEach-Object { Write-Error $_ }
    throw "Repository safety audit failed with $($failures.Count) finding(s)."
}
[pscustomobject]@{ FilesScanned=$files.Count; ForbiddenFindings=0; Root=$root }
