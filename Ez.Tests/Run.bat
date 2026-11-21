@echo off
setlocal EnableDelayedExpansion

set "ROOT=%~dp0.."
for %%I in ("%ROOT%") do set "ROOT=%%~fI"

if not defined EZLIB set "EZLIB=%ROOT%\Ez.Library"

set "EZEXE=%ROOT%\Ez.CLI\bin\ez.exe"
if not exist "%EZEXE%" (
	echo [ERROR] No Ez compiler.
	exit /b 1
)

set /a PASS_COUNT=0
set /a FAIL_COUNT=0

echo === Running Pass Tests ===
pushd "%~dp0Pass"
for %%F in (*.ez) do (
	"%EZEXE%" %%~nF -run > "!TEMP!\ez_test_out.txt" 2>&1
	if !ERRORLEVEL! EQU 0 (
		echo   [PASS] Pass\%%~nxF
		set /a PASS_COUNT+=1
	) else (
		echo   [FAIL] Pass\%%~nxF
		type "!TEMP!\ez_test_out.txt"
		set /a FAIL_COUNT+=1
	)
)
if exist ".ez" rd /s /q ".ez"
popd

echo.
echo === Running Fail Tests ===
for /d %%D in ("%~dp0Fail\*") do (
	pushd "%%~fD"
	for %%F in (*.ez) do (
		"%EZEXE%" %%~nF -check > "!TEMP!\ez_test_out.txt" 2>&1
		if !ERRORLEVEL! NEQ 0 (
			echo   [PASS] Fail\%%~nxD\%%~nxF
			set /a PASS_COUNT+=1
		) else (
			echo   [FAIL] Fail\%%~nxD\%%~nxF ^(expected failure, but succeeded^)
			set /a FAIL_COUNT+=1
		)
	)
	if exist ".ez" rd /s /q ".ez"
	popd
)

if exist "!TEMP!\ez_test_out.txt" del /q "!TEMP!\ez_test_out.txt"

echo.
echo === Summary: !PASS_COUNT! passed, !FAIL_COUNT! failed ===
if !FAIL_COUNT! NEQ 0 exit /b 1
exit /b 0
