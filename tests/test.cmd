@echo off
rem Tests without a window, only in tests\work. With the folder of DCS World as argument also all its built-in presets are read:
rem   tests\test.cmd "C:\Program Files\Eagle Dynamics\DCS World" ["%USERPROFILE%\Saved Games\DCS"]      (own presets are copied first)
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
cd /d "%~dp0.."
if not exist tests\work mkdir tests\work
"%CSC%" /nologo /codepage:65001 /target:exe /main:CoreTest /out:tests\work\CoreTest.exe @sources.rsp tests\CoreTest.cs || exit /b 1
"%~dp0work\CoreTest.exe" tests\work %1 %2
exit /b %errorlevel%
