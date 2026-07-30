@echo off
chcp 65001 >nul
setlocal
set "PWSH="
if exist "%ProgramFiles%\PowerShell\7\pwsh.exe" set "PWSH=%ProgramFiles%\PowerShell\7\pwsh.exe"
if not defined PWSH if exist "%LOCALAPPDATA%\Programs\PowerShell\7\pwsh.exe" set "PWSH=%LOCALAPPDATA%\Programs\PowerShell\7\pwsh.exe"
if not defined PWSH for %%P in (pwsh.exe) do set "PWSH=%%~$PATH:P"
if defined PWSH goto run
echo [错误] 未找到 PowerShell 7（pwsh.exe）。
echo 请先安装 PowerShell 7，然后重新运行本文件。
pause
exit /b 1
:run
"%PWSH%" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0一键安装补丁.ps1"
set "EXITCODE=%ERRORLEVEL%"
if not "%EXITCODE%"=="0" pause
exit /b %EXITCODE%