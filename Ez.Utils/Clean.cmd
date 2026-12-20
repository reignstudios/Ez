@echo off
setlocal EnableDelayedExpansion

rem Removes the build output of Ez programs in the examples, projects and tests.
rem A `bin` folder is removed when it holds an Ez `cache` folder. A `cache` folder
rem inside a custom build folder (such as `Build`) is removed on its own.
rem The compiler's own output (Ez.Driver\bin) is not touched.

set "ROOT=%~dp0.."
for %%I in ("%ROOT%") do set "ROOT=%%~fI"

set /a COUNT=0
for %%R in (Ez.Examples Ez.Projects Ez.Tests) do (
	if exist "%ROOT%\%%R\" (
		for /f "delims=" %%D in ('dir /s /b /ad "%ROOT%\%%R\cache" 2^>nul') do (
			call :clean "%%D"
		)
	)
)

echo Removed !COUNT! folder^(s^).
exit /b 0

:clean
set "CACHE_DIR=%~1"
if not exist "%CACHE_DIR%\" exit /b 0
for %%P in ("%CACHE_DIR%\..") do (
	set "PARENT_DIR=%%~fP"
	set "PARENT_NAME=%%~nxP"
)
if /i "%PARENT_NAME%"=="bin" (
	echo   %PARENT_DIR%
	rd /s /q "%PARENT_DIR%"
) else (
	echo   %CACHE_DIR%
	rd /s /q "%CACHE_DIR%"
)
set /a COUNT+=1
exit /b 0
