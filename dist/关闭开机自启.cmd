@echo off
chcp 65001 >nul
setlocal
rem 关闭开机自启
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v HiddenDesk /f >nul 2>&1
if errorlevel 1 (
    echo [i] 本来就没有设置开机自启
) else (
    echo [ok] 已关闭开机自启
)
rem 顺带清掉老版本的项
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v HiddenTray /f >nul 2>&1
pause
