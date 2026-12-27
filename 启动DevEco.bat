@echo off
if not exist "%APPDATA%\npm\deveco.cmd" (
  echo [ERROR] deveco.cmd was not found:
  echo %APPDATA%\npm\deveco.cmd
  pause
  exit /b 1
)

call "%APPDATA%\npm\deveco.cmd"

echo.
pause
