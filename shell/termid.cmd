@echo off
rem TermIdentity for cmd.exe. Put this file's folder on PATH (install.ps1 does it).
rem cmd restores its own title after each command, so this wrapper sets it again with `title`.
setlocal
set "TID_EXE=%~dp0termid.exe"
if not exist "%TID_EXE%" set "TID_EXE=%LOCALAPPDATA%\Programs\TermIdentity\termid.exe"
set "TID_FILE=%TEMP%\termid-%RANDOM%%RANDOM%.tag"
if /i "%~1"=="set" ("%TID_EXE%" %* --tag-file "%TID_FILE%") else if /i "%~1"=="preset" ("%TID_EXE%" %* --tag-file "%TID_FILE%") else ("%TID_EXE%" %*)
set "TID_RC=%ERRORLEVEL%"
if not exist "%TID_FILE%" exit /b %TID_RC%
for /f "tokens=2 delims=:" %%c in ('chcp') do set "TID_CP=%%c"
chcp 65001 >nul
set /p TID_TAG=<"%TID_FILE%"
del "%TID_FILE%" >nul 2>&1
title %TID_TAG%
chcp %TID_CP% >nul
exit /b %TID_RC%
