@echo off
setlocal
cd /d "%~dp0"

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Could not find .NET Framework 4.x csc.exe compiler.
    pause
    exit /b 1
)

set "ICON_FLAG="
if exist "monitor.ico" set "ICON_FLAG=/win32icon:monitor.ico"

"%CSC%" /target:winexe %ICON_FLAG% /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:SimpleDisplaySwitcher.exe SimpleDisplaySwitcher.cs
if errorlevel 1 (
    echo.
    echo Build failed. If SimpleDisplaySwitcher.exe is running, close it (including the tray icon) and try again.
    pause
    exit /b 1
)

echo.
echo Built SimpleDisplaySwitcher.exe successfully.
pause