@echo off
REM ============================================================
REM  FSToolkit.Next v10.0.5  -  by James Elliott
REM  Build + deploy to USB, ready to run cleanly.
REM  Usage:  build.bat [USB_DRIVE_LETTER]      e.g.  build.bat D
REM ============================================================
setlocal
if "%~1"=="" (set USB=D) else (set USB=%~1)

echo.
echo  Building FSToolkit.Next v10.0.5 ...
echo.
dotnet publish src\FSToolkit.App\FSToolkit.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false --nologo
if errorlevel 1 ( echo. & echo  BUILD FAILED - see errors above. & exit /b 1 )

set OUT=src\FSToolkit.App\bin\Release\net8.0-windows\win-x64\publish
set DEST=%USB%:\FSToolkit

echo.
echo  Deploying to %DEST% ...
if not exist "%DEST%" mkdir "%DEST%"
xcopy /E /Y /I "%OUT%\*" "%DEST%\" >nul

REM --- Bundle PowerShell built-in modules so the app runs without them missing ---
echo  Bundling PowerShell modules ...
for /f "delims=" %%D in ('dir /b /ad "%USERPROFILE%\.nuget\packages\microsoft.powershell.sdk" 2^>nul') do set PSSDK=%%D
set MODSRC=%USERPROFILE%\.nuget\packages\microsoft.powershell.sdk\%PSSDK%\contentFiles\any\any\runtimes\win\lib\net8.0\Modules
if exist "%MODSRC%" (
    if not exist "%DEST%\Modules" mkdir "%DEST%\Modules"
    xcopy /E /Y /I "%MODSRC%\*" "%DEST%\Modules\" >nul
    echo  Modules bundled.
) else (
    echo  WARNING: PowerShell modules not found in NuGet cache. App may report missing modules.
)

REM --- portable.flag so audit.db + settings.json live on the USB ---
echo Presence of this file puts FSToolkit.Next in portable mode.> "%DEST%\portable.flag"

echo.
echo  ============================================================
echo   DONE.  Launch:  %DEST%\FSToolkit.Next.exe
echo  ============================================================
endlocal
