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

set "EZEXE=%ROOT%\Ez.Driver\bin\ez.exe"
if not exist "%EZEXE%" (
	echo [ERROR] No Ez compiler.
	exit /b 1
)

set "TEST_DIR=%~dp0Fail\%MOD_NAME%"
set "TEST_FILE=%TEST_DIR%\%MOD_NAME%.ez"
if not exist "%TEST_FILE%" (
	echo [ERROR] Fail test not found: Fail\%MOD_NAME%\%MOD_NAME%.ez
	exit /b 1
)

pushd "%TEST_DIR%"
"%EZEXE%" check "%MOD_NAME%" > "!TEMP!\ez_test_out.txt" 2>&1
set "TEST_ERR=!ERRORLEVEL!"
if !TEST_ERR! NEQ 0 (
	echo   [PASS] Fail\%MOD_NAME%\%MOD_NAME%.ez
	set "EXIT_CODE=0"
) else (
	echo   [FAIL] Fail\%MOD_NAME%\%MOD_NAME%.ez ^(expected failure, but succeeded^)
	set "EXIT_CODE=1"
)
if exist ".ez" rd /s /q ".ez"
if "%EZ_KEEP_CACHE%"=="" (
	if exist "!TEMP!\ez_test_out.txt" del /q "!TEMP!\ez_test_out.txt"
)
popd

exit /b !EXIT_CODE!
