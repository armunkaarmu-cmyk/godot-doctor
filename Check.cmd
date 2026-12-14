@echo off
setlocal
if "%~1"=="" (
 echo Drag a Godot project folder or project.godot onto Check.cmd.
 pause
 exit /b 2
)
set "project=%~f1"
if /i "%~nx1"=="project.godot" set "project=%~dp1."
set "exe=%~dp0godot-doctor.exe"
if not exist "%exe%" set "exe=%~dp0target\release\godot-doctor.exe"
if not exist "%~dp0reports" mkdir "%~dp0reports"
set "report=%~dp0reports\scan-%RANDOM%-%RANDOM%.html"
"%exe%" "%project%" --html "%report%"
set "result=%errorlevel%"
if %result% LSS 2 start "" "%report%"
pause
exit /b %result%
