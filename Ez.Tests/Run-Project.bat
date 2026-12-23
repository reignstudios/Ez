@echo off
setlocal

if "%~1"=="" (
	echo Usage: %~nx0 ^<ProjectTestName^>
	exit /b 1
)

rem Project tests are scripts: Project\<Name>\Test.ps1, run by Run-Project.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Run-Project.ps1" "%~1"
exit /b %ERRORLEVEL%
