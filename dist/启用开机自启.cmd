@echo off
chcp 65001 >nul
setlocal
rem 启用开机自启：开机时 HiddenTray 自动创建隐藏桌面 + 启动微信和控制台
set "EXE=%~dp0HiddenTray.exe"
if not exist "%EXE%" (
    echo [x] 找不到 HiddenTray.exe
    pause
    exit /b 1
)
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v HiddenTray /t REG_SZ /d "\"%EXE%\" --autostart" /f
if errorlevel 1 (
    echo [x] 写入注册表失败
) else (
    echo [ok] 已启用开机自启
    echo      %EXE% --autostart
)
pause
