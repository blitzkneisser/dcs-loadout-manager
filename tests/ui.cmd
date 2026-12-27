@echo off
rem UI test (opens the window for some seconds, needs a desktop). Works on a copy of the presets; screenshots go to tests\work_ui.
rem   tests\ui.cmd "folder of DCS World" ["Saved Games\DCS" to copy the presets from]
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
cd /d "%~dp0.."
if not exist tests\work_ui mkdir tests\work_ui
"%CSC%" /nologo /codepage:65001 /target:exe /main:UiTest /out:tests\work_ui\UiTest.exe @sources.rsp src\Dialogs.cs src\MainForm.cs tests\UiTest.cs || exit /b 1
"%~dp0work_ui\UiTest.exe" %*
exit /b %errorlevel%
