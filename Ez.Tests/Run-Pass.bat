@echo off
setlocal EnableDelayedExpansion

if "%~1"=="" (
	echo Usage: %~nx0 ^<EzModuleName^>
	exit /b 1
)

set "MOD_NAME=%~n1"
set "ROOT=%~dp0.."
for %%I in ("%ROOT%") do set "ROOT=%%~fI"

if not defined EZLIB set "EZLIB=%ROOT%\Ez.Library"
if not defined EZLIBC set "EZLIBC=%ROOT%\Ez.Library.C"

set "EZEXE=%ROOT%\Ez.CLI\bin\ez.exe"
if not exist "%EZEXE%" (
	echo [ERROR] No Ez compiler.
	exit /b 1
)

set "TEST_FILE=%~dp0Pass\%MOD_NAME%.ez"
if not exist "%TEST_FILE%" (
	echo [ERROR] Pass test not found: Pass\%MOD_NAME%.ez
	exit /b 1
)

pushd "%~dp0Pass"
"%EZEXE%" test "%MOD_NAME%" > "!TEMP!\ez_test_out.txt" 2>&1
set "TEST_ERR=!ERRORLEVEL!"
if !TEST_ERR! EQU 0 (
	echo   [PASS] Pass\%MOD_NAME%.ez
) else (
	echo   [FAIL] Pass\%MOD_NAME%.ez
	type "!TEMP!\ez_test_out.txt"
)
if "%EZ_KEEP_CACHE%"=="" (
	if exist ".ez" rd /s /q ".ez"
	if exist "!TEMP!\ez_test_out.txt" del /q "!TEMP!\ez_test_out.txt"
)
popd

exit /b !TEST_ERR!
