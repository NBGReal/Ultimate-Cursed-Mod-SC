@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "DOTNET=dotnet"

call :find_sdk
if "%FOUND%"=="1" goto build

echo .NET 10 SDK was not found.
where winget >nul 2>&1
if errorlevel 1 (
    echo winget is not available on this PC.
    echo Install the .NET 10 SDK manually: https://dotnet.microsoft.com/download/dotnet/10.0
    goto fail
)
choice /c YN /m "Install the .NET 10 SDK now with winget"
if errorlevel 2 (
    echo Cancelled. The .NET 10 SDK is required to build.
    goto fail
)
winget install --id Microsoft.DotNet.SDK.10 --exact --source winget --accept-package-agreements --accept-source-agreements
if errorlevel 1 (
    echo winget could not install the SDK. Try the manual download: https://dotnet.microsoft.com/download/dotnet/10.0
    goto fail
)
call :find_sdk
if not "%FOUND%"=="1" (
    echo The SDK was installed, but this window can't see it yet.
    echo Close this window, open a new one, and run compile.bat again.
    goto fail
)

:build
if not exist UCM.csproj (
    echo UCM.csproj not found next to compile.bat.
    goto fail
)
"%DOTNET%" build UCM.csproj -c Release
if errorlevel 1 (
    echo Build failed, see the errors above.
    goto fail
)
if not exist "bin\Release\UCM.scmod" (
    echo Built, but bin\Release\UCM.scmod was not found.
    goto fail
)
copy /y "bin\Release\UCM.scmod" "UCM.scmod" >nul
echo Built UCM.scmod
call :maybe_pause
exit /b 0

:fail
call :maybe_pause
exit /b 1

:find_sdk
set "FOUND=0"
call :try dotnet
if "%FOUND%"=="1" exit /b 0
if exist "%ProgramFiles%\dotnet\dotnet.exe" call :try "%ProgramFiles%\dotnet\dotnet.exe"
exit /b 0

:try
"%~1" --list-sdks 2>nul | findstr /b /c:"10." >nul
if not errorlevel 1 (
    set "FOUND=1"
    set "DOTNET=%~1"
)
exit /b 0

:maybe_pause
rem Only pause when the script was started by double-clicking, so the window stays readable.
echo %cmdcmdline% | find /i "/c" >nul && pause
exit /b 0
