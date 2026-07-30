# Chinese Release Package Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将 GitHub 仓库首页改为中文，并发布可双击运行的一键补丁 ZIP。

**Architecture:** 仓库继续只保存原创补丁器源码与规则。一键包包含批处理入口、图形化 PowerShell 入口及补丁器必需源码；用户选择自有 MangaMeeya 目录后，程序在相邻位置创建独立兼容版目录，不修改原目录。

**Tech Stack:** PowerShell 7、Windows Forms 文件夹选择器、.NET Framework C# 编译器、GitHub Releases API、ZIP/SHA-256。

---

### Task 1: 中文仓库首页

**Files:**
- Modify: `README.md`

- [ ] 用中文说明功能、限制、支持哈希、安装方式、鼠标绑定范围和开源边界。
- [ ] 将 Release 一键包作为普通用户首选使用方式。

### Task 2: 一键补丁入口

**Files:**
- Create: `release-template/一键安装补丁.cmd`
- Create: `release-template/一键安装补丁.ps1`
- Create: `tests/Test-OneClickPackage.ps1`

- [ ] 批处理入口定位 PowerShell 7，显示清晰错误并保持窗口可读。
- [ ] PowerShell 入口显示中文文件夹选择器，调用现有哈希校验补丁器，并在成功后打开输出目录。
- [ ] 测试入口文件、相对路径、参数传递和打包必需文件清单。

### Task 3: Release 包组装

**Files:**
- Create: `scripts/New-ReleasePackage.ps1`
- Modify: `.gitignore`
- Modify: `.github/workflows/ci.yml`

- [ ] 将入口文件、脚本、规则、启动器源码及许可文件复制到临时目录。
- [ ] 生成版本信息和 SHA-256 校验文件，再创建 ZIP。
- [ ] CI 运行一键包测试并验证 Release 包可以成功生成。

### Task 4: 验证、提交与发布

**Files:**
- Modify: Git history and GitHub Release metadata

- [ ] 运行单元测试、一键包测试、构建、端到端真实基线补丁、安全审计和 Release ZIP 解包检查。
- [ ] 提交并推送 `main`。
- [ ] 创建 `v1.0.0` 中文 Release，上传 ZIP 和 SHA-256 文件。
- [ ] 验证远端附件大小、摘要、CI 和公开下载地址。