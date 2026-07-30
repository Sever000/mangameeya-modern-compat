# MangaMeeya Modern Compatibility Patcher Publication Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Publish a GitHub repository that contains only original compatibility-layer source, hash-verified patch rules, build/test scripts, and licensing documentation; users supply their own supported MangaMeeya binary.

**Architecture:** A PowerShell 7 entry point validates the input SHA-256, copies the user-supplied installation into a separate output directory, applies bounded byte patches, compiles the original C# launcher source, and records an auditable manifest. No MangaMeeya executable, extracted resource image, third-party runtime, plugin, cache, backup, or copyrighted test media is committed.

**Tech Stack:** PowerShell 7, Python 3, .NET Framework C# compiler, Git, GitHub Actions.

---

### Task 1: Repository policy and boundaries

**Files:**
- Create: `README.md`
- Create: `LICENSE`
- Create: `LICENSE_SCOPE.md`
- Create: `THIRD_PARTY_NOTICES.md`
- Create: `SECURITY.md`
- Create: `.gitignore`

- [ ] Document that users must supply a lawfully obtained supported binary.
- [ ] State that the repository license covers only original launcher, patcher, tests, and documentation.
- [ ] Exclude executables, DLLs, plugins, archives, media, configurations, caches, and backups.

### Task 2: Hash-verified patcher

**Files:**
- Create: `patches/supported-binaries.json`
- Create: `patches/tooltip-patches.json`
- Create: `scripts/Apply-MangaMeeyaCompat.ps1`
- Create: `scripts/Restore-MangaMeeyaBackup.ps1`
- Create: `scripts/Test-RepositorySafety.ps1`

- [ ] Validate SHA-256 before any write.
- [ ] Verify every expected original byte sequence before replacement.
- [ ] Patch a copied output tree, never the user input in place by default.
- [ ] Generate a manifest containing input, output, launcher, and ruleset hashes.

### Task 3: Original compatibility launcher

**Files:**
- Create: `src/launcher/MangaMeeyaLauncher.cs`
- Create: `scripts/Build-Launcher.ps1`

- [ ] Include only original compatibility code.
- [ ] Compile using the installed .NET Framework C# compiler.
- [ ] Verify no diagnostic logs, absolute local paths, or bundled third-party binaries remain.

### Task 4: Tests and CI

**Files:**
- Create: `tests/Test-Patcher.ps1`
- Create: `.github/workflows/ci.yml`

- [ ] Test rejection of unknown hashes.
- [ ] Test bounded byte patching on a synthetic fixture.
- [ ] Test repository safety policy.
- [ ] Compile the launcher on Windows CI.

### Task 5: Publication

**Files:**
- Modify: all repository files after audit

- [ ] Initialize Git and commit the audited repository.
- [ ] Create a public GitHub repository without generated binaries.
- [ ] Push the default branch.
- [ ] Verify the remote file list contains no prohibited artifacts.
