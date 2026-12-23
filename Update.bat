@echo off
setlocal enabledelayedexpansion
title LuxPresenter - Patch Updater

echo ========================================================
echo             LuxPresenter Quick Patch Updater
echo ========================================================
echo.

:: 2. Locate installation directory
echo [2/4] Locating LuxPresenter installation folder...
set "TARGET_DIR="

:: Check if running directly inside the installation directory
if exist "%~dp0coreclr.dll" if exist "%~dp0LuxPresenter.exe" set "TARGET_DIR=%~dp0"

:: Check Inno Setup registry entries
if not defined TARGET_DIR for /f "tokens=2* delims=	 " %%A in ('reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{D1A3961E-745B-4C6A-914F-94B5E8BC2901}_is1" /v InstallLocation 2^>nul') do if exist "%%B\LuxPresenter.exe" set "TARGET_DIR=%%B"
if not defined TARGET_DIR for /f "tokens=2* delims=	 " %%A in ('reg query "HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\{D1A3961E-745B-4C6A-914F-94B5E8BC2901}_is1" /v InstallLocation 2^>nul') do if exist "%%B\LuxPresenter.exe" set "TARGET_DIR=%%B"

:: Check standard installation locations
if not defined TARGET_DIR if exist "%LocalAppData%\Programs\LuxPresenter\LuxPresenter.exe" set "TARGET_DIR=%LocalAppData%\Programs\LuxPresenter"
if not defined TARGET_DIR if exist "%ProgramFiles%\LuxPresenter\LuxPresenter.exe" set "TARGET_DIR=%ProgramFiles%\LuxPresenter"
if not defined TARGET_DIR if exist "C:\Program Files (x86)\LuxPresenter\LuxPresenter.exe" set "TARGET_DIR=C:\Program Files (x86)\LuxPresenter"
if not defined TARGET_DIR if exist "E:\LuxPresenter\Build\LuxPresenter.exe" set "TARGET_DIR=E:\LuxPresenter\Build"
if not defined TARGET_DIR if exist "E:\LuxPresenter\Portable\LuxPresenter.exe" set "TARGET_DIR=E:\LuxPresenter\Portable"

:: If still not defined, ask user
if not defined TARGET_DIR (
    echo [PROMPT] Could not automatically detect LuxPresenter installation directory.
    set /p "TARGET_DIR=Please enter the path to your LuxPresenter installation folder: "
    if defined TARGET_DIR set "TARGET_DIR=!TARGET_DIR:"=!"
)

if not defined TARGET_DIR goto :NOT_FOUND
if not exist "!TARGET_DIR!\LuxPresenter.exe" goto :NOT_FOUND

:: Check admin privileges for Program Files
net session >nul 2>&1
if errorlevel 1 (
    echo !TARGET_DIR! | findstr /i /c:"Program Files" >nul
    if not errorlevel 1 (
        echo [INFO] Administrator permission required to update Program Files.
        echo Requesting elevation...
        powershell -NoProfile -Command "Start-Process cmd.exe -ArgumentList '/c \"\"%~f0\"\"' -Verb RunAs"
        exit /b
    )
)

:: Leave running user sessions intact. Locked files are reported as copy failures.
tasklist /FI "IMAGENAME eq LuxPresenter.exe" /NH | findstr /I /C:"LuxPresenter.exe" >nul
if not errorlevel 1 (
    echo Close LuxPresenter before applying this patch.
    pause
    exit /b 1
)
if not exist "%~dp0LuxPresenter.dll" goto :COPY_FAILED
echo Found installation at: "!TARGET_DIR!"

:: 3. Copy application binaries, libraries, scripts, and dependencies
echo [3/4] Applying application and runtime updates...
if exist "%~dp0LuxPresenter.dll" (
    copy /Y "%~dp0LuxPresenter.dll" "!TARGET_DIR!\LuxPresenter.dll" >nul
    if errorlevel 1 goto :COPY_FAILED
)

if exist "%~dp0LuxPresenter.exe" (
    copy /Y "%~dp0LuxPresenter.exe" "!TARGET_DIR!\LuxPresenter.exe" >nul
    if errorlevel 1 goto :COPY_FAILED
)

:: Copy all supporting DLLs and JSON dependencies from patch
copy /Y "%~dp0*.dll" "!TARGET_DIR!\" >nul 2>&1
if errorlevel 1 goto :COPY_FAILED
copy /Y "%~dp0*.json" "!TARGET_DIR!\" >nul 2>&1
if errorlevel 1 goto :COPY_FAILED

if exist "%~dp0impress_bridge.py" (
    copy /Y "%~dp0impress_bridge.py" "!TARGET_DIR!\impress_bridge.py" >nul
    if errorlevel 1 goto :COPY_FAILED
)

if exist "%~dp0Data\bibles.json" (
    if not exist "!TARGET_DIR!\Data" mkdir "!TARGET_DIR!\Data" >nul 2>&1
    copy /Y "%~dp0Data\bibles.json" "!TARGET_DIR!\Data\bibles.json" >nul
    if errorlevel 1 goto :COPY_FAILED
    if exist "%AppData%\LuxPresenter\Data" (
        copy /Y "%~dp0Data\bibles.json" "%AppData%\LuxPresenter\Data\bibles.json" >nul
        if errorlevel 1 goto :COPY_FAILED
    )
)

:: 4. Copy LibreOffice Portable Engine if present in update package
if exist "%~dp0Engines\LibreOffice" (
    echo [4/4] Installing LibreOffice Presentation Engine...
    echo (This may take a moment, please wait...)
    robocopy "%~dp0Engines\LibreOffice" "!TARGET_DIR!\Engines\LibreOffice" /E /NFL /NDL /NJH /NJS /nc /ns /np >nul 2>&1
    if errorlevel 8 goto :COPY_FAILED
)

echo.
echo ========================================================
echo   UPDATE SUCCESSFUL: LuxPresenter is now up to date.
echo ========================================================
echo.
pause
exit /b 0

:NOT_FOUND
echo.
echo ========================================================
echo [ERROR] LuxPresenter installation folder was not found.
echo Please copy the patch files manually into your
echo LuxPresenter installation folder.
echo ========================================================
echo.
pause
exit /b 1

:COPY_FAILED
echo.
echo ========================================================
echo [ERROR] Patch files could not be copied. Check the package, permissions and open files.
echo If installed in Program Files, please right-click
echo 'Update.bat' and select 'Run as administrator'.
echo ========================================================
echo.
pause
exit /b 1
