@echo off
chcp 65001 > nul
echo Compiling D-Day_Desk.exe ...

set CSC=
for %%v in (4.0.30319) do (
    if exist "C:\Windows\Microsoft.NET\Framework64\v%%v\csc.exe" (
        set "CSC=C:\Windows\Microsoft.NET\Framework64\v%%v\csc.exe"
    )
    if exist "C:\Windows\Microsoft.NET\Framework\v%%v\csc.exe" (
        if not defined CSC set "CSC=C:\Windows\Microsoft.NET\Framework\v%%v\csc.exe"
    )
)

if not defined CSC (
    echo ERROR: csc.exe not found.
    pause & exit /b 1
)

rem Remove old build first so a failed compile is not reported as success
if exist "%~dp0D-Day_Desk.exe" del "%~dp0D-Day_Desk.exe" 2> nul
if exist "%~dp0D-Day_Desk.exe" (
    echo ERROR: D-Day_Desk.exe is still running.
    echo Right-click its icon in the system tray, click the last menu item, then run this again.
    pause & exit /b 1
)

rem Embed the changelog so the app can show it (Settings, About)
set RES=
if exist "%~dp0CHANGELOG.md" set RES=/resource:"%~dp0CHANGELOG.md",CHANGELOG.md

"%CSC%" /target:winexe /out:"%~dp0D-Day_Desk.exe" ^
    /reference:System.Windows.Forms.dll ^
    /reference:System.Drawing.dll ^
    /win32icon:"%~dp0icon.ico" %RES% ^
    "%~dp0D-Day_Desk.cs"

if exist "%~dp0D-Day_Desk.exe" (
    echo.
    echo [SUCCESS] D-Day_Desk.exe created!
    echo Now run D-Day_Desk.exe directly.
) else (
    echo [FAILED] Compilation failed.
)
pause
