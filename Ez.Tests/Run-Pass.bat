@echo off
setlocal EnableDelayedExpansion

if "%~1"=="" (
	echo Usage: %~nx0 ^<EzModuleName^> [ez arguments, e.g. -rebuild]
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

rem Pass tests are grouped by category: Pass\<Group>\<Name>.ez
set "TEST_GROUP="
for /d %%D in ("%~dp0Pass\*") do (
	if exist "%%D\%MOD_NAME%.ez" set "TEST_GROUP=%%~nxD"
)
if not defined TEST_GROUP (
	echo [ERROR] Pass test not found: Pass\*\%MOD_NAME%.ez
	exit /b 1
)

rem The group's .ez cache is kept between runs; pass -rebuild to bypass it.
pushd "%~dp0Pass\%TEST_GROUP%"
"%EZEXE%" test "%MOD_NAME%" %2 %3 %4 > "!TEMP!\ez_test_out.txt" 2>&1
set "TEST_ERR=!ERRORLEVEL!"
if !TEST_ERR! EQU 0 (
	echo   [PASS] Pass\%TEST_GROUP%\%MOD_NAME%.ez
) else (
	echo   [FAIL] Pass\%TEST_GROUP%\%MOD_NAME%.ez
	type "!TEMP!\ez_test_out.txt"
)
if "%EZ_KEEP_CACHE%"=="" (
	if exist "!TEMP!\ez_test_out.txt" del /q "!TEMP!\ez_test_out.txt"
)
popd

exit /b !TEST_ERR!
