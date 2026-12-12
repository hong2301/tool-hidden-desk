@echo off
setlocal

rem Rebuild both exes (double-click this file).
rem   HiddenTray.exe  启动器（托盘，主桌面）
rem   Console.exe     桌面控制台（隐藏桌面里运行）
rem All paths are relative / system variables.

set "HERE=%~dp0"
set "ROOT=%HERE%.."
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [x] csc.exe not found ^(need .NET Framework 4^)
    pause
    exit /b 1
)

if not exist "%ROOT%\dist" mkdir "%ROOT%\dist"

"%CSC%" /nologo /target:winexe /win32icon:"%HERE%hidden_desk.ico" /out:"%ROOT%\dist\HiddenTray.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%HERE%Tray.cs" "%HERE%Desk.cs" "%HERE%Cfg.cs"
if errorlevel 1 goto fail

"%CSC%" /nologo /target:winexe /win32icon:"%HERE%console.ico" /out:"%ROOT%\dist\Console.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%HERE%Console.cs" "%HERE%Desk.cs" "%HERE%Cfg.cs"
if errorlevel 1 goto fail

echo [ok] built:
echo   %ROOT%\dist\HiddenTray.exe
echo   %ROOT%\dist\Console.exe
pause
exit /b 0

:fail
echo [x] build failed
pause
exit /b 1
