@echo off
rem Booth starter: runs IGL.exe and starts it again if it crashes. IGL.exe also runs without this.
rem Exit code 0 is staff quitting. Five crashes within 10 minutes stop the loop.
rem Writes time and exit code only, to booth.log in the game's user folder (under 16 KB).
setlocal
set "GAME=%~dp0IGL.exe"
set "DIR=%APPDATA%\Godot\app_userdata\IGL"
set "LOG=%DIR%\booth.log"
if not exist "%DIR%" mkdir "%DIR%"
rem Times of the last four crashes, newest in T1.
set T1=0
set T2=0
set T3=0
set T4=0

:run
"%GAME%"
set CODE=%errorlevel%
rem The 0 after the size keeps the test valid when there is no log yet: over 16000 bytes starts again.
for %%F in ("%LOG%") do if %%~zF0 gtr 160000 del "%LOG%"
>>"%LOG%" echo %date% %time% exit %CODE%
rem A crash code is negative, so compare the number itself: "if errorlevel 1" would miss it.
if "%CODE%"=="0" exit /b 0
set NOW=0
for /f %%T in ('powershell -NoProfile -Command "Start-Sleep 2; [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()"') do set NOW=%%T
set /a SINCE=NOW-T4
set T4=%T3%
set T3=%T2%
set T2=%T1%
set T1=%NOW%
if %SINCE% geq 600 goto run

color 4F
echo.
echo   CALL STAFF
echo.
echo   IGL stopped 5 times in 10 minutes. Restart the PC, then start this file again.
echo.
pause
exit /b 1
