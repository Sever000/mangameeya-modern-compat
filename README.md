# MangaMeeya 现代 Windows 兼容补丁器

这是一个面向 **MangaMeeya 7.4** 的第三方兼容补丁项目，用于改善现代 Windows 环境下的中文界面、GIF 播放、鼠标绑定导航、高 DPI 显示及现代图片格式兼容性。

> 本项目不是 MangaMeeya 官方版本，与原作者及权利人没有隶属或背书关系。仓库和发布包均不包含 MangaMeeya 原程序；使用者需要自行准备合法取得的受支持版本。

## 普通用户：下载一键补丁包

1. 打开仓库的 [Releases](https://github.com/Sever000/mangameeya-modern-compat/releases) 页面。
2. 下载最新的 `MangaMeeya-modern-compat-vX.Y.Z.zip`。
3. 解压 ZIP，双击 **`一键安装补丁.cmd`**。
4. 选择你自己的 MangaMeeya 程序目录。
5. 补丁器会在原目录旁创建新的“兼容版”目录，不会覆盖原目录。
6. 从新目录运行 **`MangaMeeya.cmd`**。

运行要求：Windows 10/11、PowerShell 7（`pwsh.exe`）、Windows 自带的 .NET Framework 4.x C# 编译器，以及受支持的 `MangaMeeya7.exe`。

## 已实现的兼容改进

- 对受支持二进制进行 SHA-256 精确识别，拒绝未知版本；
- 85 条有容量边界检查的 UTF-8 界面与悬浮提示汉化；
- 设置页、鼠标设置、标签页和常见前端控件的中文显示适配；
- 底部工具栏、高 DPI 缩放和典型控件尺寸兼容；
- GIF 动图完整循环播放；
- GIF 播放期间保留当前鼠标绑定的文件导航行为；
- 左键和右键绑定分别判断，不擅自改写用户的其他鼠标功能；
- 可选 ImageMagick 现代格式转换路径；
- 输入、输出、启动器和规则集哈希记录；
- 原目录只读式处理，始终生成独立输出目录。

## GIF 与鼠标绑定范围

兼容启动器动态读取 `MangaMeeya.ini` 的 `[MouseKeyConfig]`：

- 左键单击绑定为 `Forward (1)` 时，单击打开下一张文件；
- 右键单击绑定为 `Backward (2)` 时，单击打开上一张文件；
- 切换到新的 GIF 后继续正常播放；
- 左右键独立判断，只修复当前已经绑定的动作；
- 不重写鼠标配置，不把其他功能强制改成前进或后退；
- 对应按钮存在双击绑定时，兼容导航路径保持停用，避免与用户配置冲突。

GIF 帧自动播放与“打开下一张/上一张文件”是两套独立逻辑，补丁器不会把它们绑定成同一个动作。

## 手动运行补丁器

```powershell
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Apply-MangaMeeyaCompat.ps1 `
  -InputDirectory 'D:\Apps\MangaMeeya74' `
  -OutputDirectory 'D:\Apps\MangaMeeya74-兼容版'
```

输入目录支持 `MangaMeeya7.exe` 位于根目录，或位于 `app\MangaMeeya7.exe`。成功后运行兼容版目录中的 `MangaMeeya.cmd`。生成的 `compat-manifest.json` 会记录输入、输出、启动器和规则集 SHA-256。

## 可选现代图片格式支持

兼容启动器可调用用户自行提供的 ImageMagick：

```text
<兼容版目录>\runtime\imagemagick\magick.exe
```

本项目不会下载或重新分发 ImageMagick、Ghostscript、7-Zip、Susie 插件或其他第三方组件。

## 支持版本与哈希验证

支持清单位于 [`patches/supported-binaries.json`](patches/supported-binaries.json)。补丁前后会验证输入文件 SHA-256、每个补丁位置的原始字节和补丁后完整文件 SHA-256。文件名或版本字符串相似并不足以通过验证。

## 构建、测试与打包

```powershell
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\tests\Test-Patcher.ps1
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\tests\Test-OneClickPackage.ps1
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Test-RepositorySafety.ps1
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Build-Launcher.ps1
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\New-ReleasePackage.ps1 -Version 1.0.0
```

## 删除生成的兼容版

```powershell
pwsh.exe -NoLogo -NoProfile -NonInteractive -File .\scripts\Restore-MangaMeeyaBackup.ps1 `
  -OutputDirectory 'D:\Apps\MangaMeeya74-兼容版'
```

清理脚本只会删除带有本补丁器标记文件的输出目录。

## 仓库与发布包不包含

- MangaMeeya 原始或修改后的可执行文件、压缩包及完整资源；
- ImageMagick、Ghostscript、7-Zip 和各类插件；
- 漫画、GIF 测试媒体、用户配置、缓存和本地路径；
- 其他社区工程中许可状态不明确的资源文件。

## 开源许可

MIT 许可证只适用于本兼容项目原创的源代码、脚本、补丁规则和文档，不授予 MangaMeeya 或任何第三方软件的许可。详见 [`LICENSE_SCOPE.md`](LICENSE_SCOPE.md)、[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) 和 [`SECURITY.md`](SECURITY.md)。

提交问题时请提供输入程序 SHA-256、Windows 版本、PowerShell 版本、复现步骤和 `compat-manifest.json`，不要上传原程序或受版权保护的漫画文件。