[CmdletBinding()]
param(
    [string]$InputDirectory,
    [string]$OutputDirectory,
    [switch]$NoGui,
    [switch]$NoOpen
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw '需要 PowerShell 7。' }
$packageRoot = $PSScriptRoot
$applyScript = Join-Path $packageRoot 'scripts\Apply-MangaMeeyaCompat.ps1'
if (-not (Test-Path -LiteralPath $applyScript -PathType Leaf)) { throw "补丁器文件不完整：$applyScript" }
function Show-Message([string]$Text,[string]$Title,[string]$Icon='Information') {
    if ($NoGui) { Write-Host "[$Title] $Text"; return }
    Add-Type -AssemblyName System.Windows.Forms
    [void][Windows.Forms.MessageBox]::Show($Text,$Title,[Windows.Forms.MessageBoxButtons]::OK,[Windows.Forms.MessageBoxIcon]::$Icon)
}
try {
    if ([string]::IsNullOrWhiteSpace($InputDirectory)) {
        Add-Type -AssemblyName System.Windows.Forms
        $dialog = [Windows.Forms.FolderBrowserDialog]::new()
        $dialog.Description = '请选择包含 MangaMeeya7.exe 的原程序目录'
        $dialog.ShowNewFolderButton = $false
        if ($dialog.ShowDialog() -ne [Windows.Forms.DialogResult]::OK) { exit 2 }
        $InputDirectory = $dialog.SelectedPath
    }
    $inputFull = (Resolve-Path -LiteralPath $InputDirectory).Path
    if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
        $parent = Split-Path -Parent $inputFull
        $name = Split-Path -Leaf $inputFull
        $OutputDirectory = Join-Path $parent ($name + '-兼容版')
        if (Test-Path -LiteralPath $OutputDirectory) {
            $OutputDirectory = Join-Path $parent ($name + '-兼容版-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
        }
    }
    & $applyScript -InputDirectory $inputFull -OutputDirectory $OutputDirectory | Out-Null
    $outputFull = [IO.Path]::GetFullPath($OutputDirectory)
    Show-Message "补丁已经生成。`n`n兼容版目录：`n$outputFull`n`n请运行其中的 MangaMeeya.cmd。" 'MangaMeeya 兼容补丁' 'Information'
    if (-not $NoOpen) { Start-Process -FilePath 'explorer.exe' -ArgumentList @($outputFull) }
    Write-Output $outputFull
    exit 0
} catch {
    Show-Message ("补丁执行失败：`n`n" + $_.Exception.Message) 'MangaMeeya 兼容补丁' 'Error'
    Write-Error $_
    exit 1
}