[CmdletBinding(SupportsShouldProcess)]
param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ne 7) { throw 'PowerShell 7 is required.' }
$target = (Resolve-Path -LiteralPath $OutputDirectory).Path
$marker = Join-Path $target '.mangameeya-compat-output'
if (-not (Test-Path -LiteralPath $marker)) { throw 'Refusing to remove a directory without the patcher output marker.' }
if ($PSCmdlet.ShouldProcess($target, 'Remove generated compatibility output directory')) {
    Remove-Item -LiteralPath $target -Recurse -Force
}
