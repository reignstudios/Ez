@echo off
setlocal EnableDelayedExpansion

set "ROOT=%~dp0.."
for %%I in ("%ROOT%") do set "ROOT=%%~fI"

if not defined EZLIB set "EZLIB=%ROOT%\Ez.Library"
if not defined EZLIBC set "EZLIBC=%ROOT%\Ez.Library.C"

set "EZEXE=%ROOT%\Ez.CLI\bin\ez.exe"
if not exist "%EZEXE%" (
	echo [ERROR] No Ez compiler.
	exit /b 1
)

set /a PASS_COUNT=0
set /a FAIL_COUNT=0
set "EZ_KEEP_CACHE=1"

echo === Running Pass Tests ===
for %%F in ("%~dp0Pass\*.ez") do (
	call "%~dp0Run-Pass.bat" %%~nF
	if !ERRORLEVEL! EQU 0 (
		set /a PASS_COUNT+=1
	) else (
		set /a FAIL_COUNT+=1
	)
)
if exist "%~dp0Pass\.ez" rd /s /q "%~dp0Pass\.ez"

echo.
echo === Running Fail Tests ===
for /d %%D in ("%~dp0Fail\*") do (
	call "%~dp0Run-Fail.bat" %%~nxD
	if !ERRORLEVEL! EQU 0 (
		set /a PASS_COUNT+=1
	) else (
		set /a FAIL_COUNT+=1
	)
)

if exist "!TEMP!\ez_test_out.txt" del /q "!TEMP!\ez_test_out.txt"

echo.
echo === Summary: !PASS_COUNT! passed, !FAIL_COUNT! failed ===
if !FAIL_COUNT! NEQ 0 exit /b 1
exit /b 0
