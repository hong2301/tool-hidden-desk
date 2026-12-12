@echo off
chcp 65001 >nul
setlocal
rem 启用开机自启：开机时 隐藏桌面控制器 自动创建隐藏桌面 + 拉起桌面控制台
set "EXE=%~dp0HiddenDesk.exe"
if not exist "%EXE%" (
    echo [x] 找不到 HiddenDesk.exe
    pause
    exit /b 1
)
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v HiddenDesk /t REG_SZ /d "\"%EXE%\" --autostart" /f
if errorlevel 1 (
    echo [x] 写入注册表失败
) else (
    echo [ok] 已启用开机自启
    echo      %EXE% --autostart
)
rem 老版本（两个 exe 时代）的注册表项，清了免得重复启动
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v HiddenTray /f >nul 2>&1
pause
