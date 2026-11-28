@echo off
setlocal

rem Rebuild HiddenTray.exe / Console.exe (double-click this file).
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

"%CSC%" /nologo /target:winexe /out:"%ROOT%\dist\HiddenTray.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%HERE%Tray.cs" "%HERE%Desk.cs" "%HERE%Cfg.cs"
if errorlevel 1 goto fail

"%CSC%" /nologo /target:winexe /out:"%ROOT%\dist\Console.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%HERE%Console.cs" "%HERE%Desk.cs" "%HERE%Cfg.cs"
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
