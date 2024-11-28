@echo off
set localPath=%~dp0
echo Running from path: %localPath%

rem Compile extension
call npm install
call npm run compile

rem Get vscode extension path
set extPath=%USERPROFILE%\.vscode\extensions\rs.vscode.ez-0.0.1
echo Installing extension to path: '%extPath%'

rem Copy extension resources
xcopy /y/e/i "%localPath%out" "%extPath%\out"
xcopy /y/e/i "%localPath%images" "%extPath%\images"
xcopy /y/e/i "%localPath%syntaxes" "%extPath%\syntaxes"
copy /y "%localPath%package.json" "%extPath%\package.json"
copy /y "%localPath%package-lock.json" "%extPath%\package-lock.json"
copy /y "%localPath%tsconfig.json" "%extPath%\tsconfig.json"
copy /y "%localPath%ezcfg.json" "%extPath%\ezcfg.json"
copy /y "%localPath%LICENSE" "%extPath%\LICENSE"