@echo off
chcp 65001 >nul
setlocal
rem 部署「隐藏桌面」到本机。双击即可：
rem   1. 先把文件拷到 %TEMP%（普通权限才能读共享盘 / 映射盘）
rem   2. 再自动提权装进 Program Files
rem
rem 默认目标目录：已有 D:\Program Files\hidden_desk 就用它，否则 C:\Program Files\hidden_desk
rem 默认共享盘：有 D:\sun_space 就用它，否则 Z:\library

set "TARGET=C:\Program Files\hidden_desk"
if exist "D:\Program Files\hidden_desk" set "TARGET=D:\Program Files\hidden_desk"

set "SUNSPACE=Z:\library"
if exist "D:\sun_space" set "SUNSPACE=D:\sun_space"

set "STAGE=%TEMP%\hidden_desk_stage"
if exist "%STAGE%" rd /s /q "%STAGE%"
mkdir "%STAGE%" >nul 2>&1

echo [i] 源目录：%~dp0
echo [i] 目标目录：%TARGET%
echo [i] 共享盘根：%SUNSPACE%
echo [i] 先拷到 %STAGE%

copy "%~dp0HiddenTray.exe" "%STAGE%" >nul || goto nofile
copy "%~dp0Console.exe" "%STAGE%" >nul || goto nofile
copy "%~dp0启用开机自启.cmd" "%STAGE%" >nul
copy "%~dp0关闭开机自启.cmd" "%STAGE%" >nul
copy "%~dp0deploy.ps1" "%TEMP%\hidden_desk_deploy.ps1" >nul || goto nofile

powershell -NoProfile -ExecutionPolicy Bypass -File "%TEMP%\hidden_desk_deploy.ps1" -Stage "%STAGE%" -TargetDir "%TARGET%" -SunSpaceDir "%SUNSPACE%"
echo.
pause
exit /b 0

:nofile
echo [x] 找不到 HiddenTray.exe / Console.exe，确认本目录（或共享盘）可访问
pause
exit /b 1
