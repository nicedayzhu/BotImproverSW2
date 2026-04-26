@echo off
setlocal

set PROJECT_DIR=%~dp0
set DEPLOY_DIR=F:\csgoserver_win\cs2\game\csgo\addons\swiftlys2\plugins\BotImproverSW2

echo [BotImproverSW2] Building...
cd /d "%PROJECT_DIR%"
dotnet build "%PROJECT_DIR%BotImproverSW2.csproj" --configuration Release -o "%PROJECT_DIR%publish"
if ERRORLEVEL 1 (
    echo [BotImproverSW2] Build FAILED.
    pause
    exit /b 1
)

echo [BotImproverSW2] Deploying to %DEPLOY_DIR%...
if not exist "%DEPLOY_DIR%" mkdir "%DEPLOY_DIR%"
copy /Y "%PROJECT_DIR%publish\BotImproverSW2.dll" "%DEPLOY_DIR%\BotImproverSW2.dll"

echo [BotImproverSW2] Deploying difficulty resources...
if not exist "%DEPLOY_DIR%\resources\difficulty\easy"   mkdir "%DEPLOY_DIR%\resources\difficulty\easy"
if not exist "%DEPLOY_DIR%\resources\difficulty\medium" mkdir "%DEPLOY_DIR%\resources\difficulty\medium"
if not exist "%DEPLOY_DIR%\resources\difficulty\hard"   mkdir "%DEPLOY_DIR%\resources\difficulty\hard"
copy /Y "%PROJECT_DIR%publish\resources\difficulty\easy\botprofile.db"   "%DEPLOY_DIR%\resources\difficulty\easy\botprofile.db"
copy /Y "%PROJECT_DIR%publish\resources\difficulty\medium\botprofile.db" "%DEPLOY_DIR%\resources\difficulty\medium\botprofile.db"
copy /Y "%PROJECT_DIR%publish\resources\difficulty\hard\botprofile.db"   "%DEPLOY_DIR%\resources\difficulty\hard\botprofile.db"

echo [BotImproverSW2] Done.
endlocal
