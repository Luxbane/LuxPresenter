@echo off
setlocal DisableDelayedExpansion
title LuxPresenter - Patch Updater
set "TARGET_DIR=%~1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0ApplyPatch.ps1"
set "PATCH_RESULT=%ERRORLEVEL%"
pause
exit /b %PATCH_RESULT%
