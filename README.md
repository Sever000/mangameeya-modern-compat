# MangaMeeya Modern Compatibility Patcher

A hash-verified, source-only compatibility patcher for user-supplied MangaMeeya 7.4 installations on modern Windows.

> This is an independent compatibility project. It is not an official MangaMeeya release and is not endorsed by the original authors or rights holders.

## What this repository contains

- Original C# compatibility launcher source.
- A PowerShell 7 patcher that validates the input SHA-256 before writing anything.
- 85 bounded UTF-8 action/tooltip translations.
- GIF file-navigation compatibility for the currently configured mouse bindings:
  - left single-click action `Forward` (`1`) opens the next file;
  - right single-click action `Backward` (`2`) opens the previous file;
  - the newly opened GIF continues playing.
- Build, audit, and regression scripts.

## What this repository does not contain

- MangaMeeya executables or archives.
- Modified MangaMeeya binaries.
- Extracted MangaMeeya resources, icons, images, or complete resource files.
- ImageMagick, Ghostscript, 7-Zip, Susie plugins, or Unicode plugins.
- Manga, images, GIF test media, user configuration, or caches.

You must provide your own lawfully obtained supported MangaMeeya installation.

## Requirements

- Windows 10 or Windows 11.
- PowerShell 7 (`pwsh.exe`).
- .NET Framework 4.x C# compiler, normally included with Windows.
- A supported `MangaMeeya7.exe`; see [`patches/supported-binaries.json`](patches/supported-binaries.json).

Optional modern-format conversion requires a user-supplied ImageMagick installation at:

```text
<generated-output>\runtime\imagemagick\magick.exe
```

ImageMagick and its delegates are not downloaded or redistributed by this project.

## Apply the patch

The patcher never changes the supplied directory in place. It creates a separate output directory.

```powershell
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Apply-MangaMeeyaCompat.ps1 `
  -InputDirectory 'D:\Apps\MangaMeeya74' `
  -OutputDirectory 'D:\Apps\MangaMeeya74-Compat'
```

The input directory may use either layout:

```text
MangaMeeya74\MangaMeeya7.exe
```

or:

```text
MangaMeeya74\app\MangaMeeya7.exe
```

On success, launch:

```text
D:\Apps\MangaMeeya74-Compat\MangaMeeya.cmd
```

The generated `compat-manifest.json` records input, output, launcher, and ruleset hashes.

## Remove generated output

```powershell
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Restore-MangaMeeyaBackup.ps1 `
  -OutputDirectory 'D:\Apps\MangaMeeya74-Compat'
```

The cleanup script only removes directories containing the patcher's marker file.

## Binding scope

The GIF navigation fix reads `[MouseKeyConfig]` dynamically. It acts only when:

- `Button_1_1=1` for left single-click `Forward`; or
- `Button_2_1=2` for right single-click `Backward`.

It does not rewrite mouse configuration, swallow the original mouse event, or assign behavior to other actions. If the corresponding double-click slot is occupied, the compatibility route stays inactive for that button.

## Supported hashes

The patcher rejects unknown binaries and verifies every original byte sequence before replacement. A similar filename or version string is not sufficient.

Do not add new hashes unless the patch set has been validated byte-for-byte and behavior-tested against that exact binary.

## Build only

```powershell
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Build-Launcher.ps1
```

Generated executables are written under `artifacts/`, which is excluded from Git.

## Tests

```powershell
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\tests\Test-Patcher.ps1
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Test-RepositorySafety.ps1
```

## Licensing

The MIT license applies only to original files authored for this compatibility project. It does not license MangaMeeya or any third-party software. See:

- [`LICENSE_SCOPE.md`](LICENSE_SCOPE.md)
- [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)

## Upstream UTF-8 resource project

A separate community project exists for MangaMeeya UTF-8 resources. This repository neither copies nor relicenses that project's resource files. Users who choose to use another project must review and comply with its own terms independently.
