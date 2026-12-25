@echo off
setlocal
cd /d "%~dp0"
echo Chari Download Manager 2.2.1 - Windows x64
echo.
echo Both options include the Torrent ^& Magnet Grabber and direct downloads.
echo This registers Chari for Chrome and Edge and adds it to Windows Default apps.
echo Close Chari first. Keep this extracted folder in a permanent location.
echo.
echo 1. Full setup with YouTube tools (Internet required for media tools)
echo 2. Offline setup with Torrent ^& Magnet Grabber (no Internet required)
echo 3. Cancel
choice /c 123 /n /m "Select 1, 2 or 3: "
if errorlevel 3 exit /b 0
if errorlevel 2 goto offline
if not errorlevel 1 exit /b 1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\setup.ps1"
goto result
:offline
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\setup.ps1" -Offline
:result
if errorlevel 1 (
 echo See the error above.
 pause
 exit /b 1
)
echo.
echo The extension can grab magnets without changing your Windows defaults.
choice /m "Open Default apps to choose Chari for MAGNET and .torrent outside the browser"
if errorlevel 2 goto finish
start "" "ms-settings:defaultapps?registeredAppUser=Chari%%20Download%%20Manager"
:finish
pause
