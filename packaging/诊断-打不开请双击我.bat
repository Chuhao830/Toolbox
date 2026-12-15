@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo ============================================================
echo   Toolbox v1.2.1 - Diagnostic Console
echo   If the main window does not open, run this and send a
echo   screenshot of this window, or the Toolbox_*.txt log file
echo   in this folder, to the developer.
echo ============================================================
echo.
echo Starting diagnostic, please wait ...
echo.
Toolbox_diag.exe
echo.
echo ------------------------------------------------------------
echo Diagnostic exited. If this window closed too fast, open the
echo Toolbox_*.txt log file in this folder and send it.
echo ------------------------------------------------------------
pause
