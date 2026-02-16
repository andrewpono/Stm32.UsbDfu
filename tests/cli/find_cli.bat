@echo off
REM ============================================================================
REM Common CLI Path Detection Logic
REM Include this at the start of test scripts with: call find_cli.bat
REM Sets CLI variable to the path of dfu.exe
REM ============================================================================

REM ============================================================================
REM Find dfu.exe in various possible locations
REM ============================================================================

REM Priority 1: Explicitly provided path via environment variable
if defined DFU_CLI_PATH (
    if exist "%DFU_CLI_PATH%" (
        set "CLI=%DFU_CLI_PATH%"
        echo [INFO] Using CLI from DFU_CLI_PATH: %CLI%
        goto :CLI_FOUND
    )
)

REM Priority 2: Current directory (if running from bin directory)
if exist "%~dp0dfu.exe" (
    set "CLI=%~dp0dfu.exe"
    echo [INFO] Using CLI from current directory: %CLI%
    goto :CLI_FOUND
)

REM Priority 3: Parent directory (if scripts are in bin\tests or similar)
if exist "%~dp0..\dfu.exe" (
    set "CLI=%~dp0..\dfu.exe"
    echo [INFO] Using CLI from parent directory: %CLI%
    goto :CLI_FOUND
)

REM Priority 4: From /test/cli/ to various build outputs
REM Check .NET Framework 4.8 Debug
if exist "%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe" (
    set "CLI=%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe"
    echo [INFO] Using CLI from .NET 4.8 Debug build: %CLI%
    goto :CLI_FOUND
)

REM Check .NET Framework 4.8 Release
if exist "%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Release\net48\dfu.exe" (
    set "CLI=%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Release\net48\dfu.exe"
    echo [INFO] Using CLI from .NET 4.8 Release build: %CLI%
    goto :CLI_FOUND
)

REM Check .NET 8.0 Debug
if exist "%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Debug\net8.0\dfu.exe" (
    set "CLI=%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Debug\net8.0\dfu.exe"
    echo [INFO] Using CLI from .NET 8.0 Debug build: %CLI%
    goto :CLI_FOUND
)

REM Check .NET 8.0 Release
if exist "%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Release\net8.0\dfu.exe" (
    set "CLI=%~dp0..\..\src\Stm32.UsbDfu.Cli\bin\Release\net8.0\dfu.exe"
    echo [INFO] Using CLI from .NET 8.0 Release build: %CLI%
    goto :CLI_FOUND
)

REM Priority 5: From project root to build outputs
REM Check from one level up (if running from project root/test)
if exist "%~dp0..\src\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe" (
    set "CLI=%~dp0..\src\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe"
    echo [INFO] Using CLI from .NET 4.8 Debug build: %CLI%
    goto :CLI_FOUND
)

if exist "%~dp0..\src\Stm32.UsbDfu.Cli\bin\Release\net48\dfu.exe" (
    set "CLI=%~dp0..\src\Stm32.UsbDfu.Cli\bin\Release\net48\dfu.exe"
    echo [INFO] Using CLI from .NET 4.8 Release build: %CLI%
    goto :CLI_FOUND
)

REM Priority 6: From /test/cli/ with alternate src folder name
if exist "%~dp0..\..\source\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe" (
    set "CLI=%~dp0..\..\source\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe"
    echo [INFO] Using CLI from alternate source location: %CLI%
    goto :CLI_FOUND
)

REM Priority 7: Check if dfu.exe is in PATH
where dfu.exe >nul 2>&1
if %ERRORLEVEL% EQU 0 (
    for /f "delims=" %%i in ('where dfu.exe') do (
        set "CLI=%%i"
        echo [INFO] Using CLI from PATH: %CLI%
        goto :CLI_FOUND
    )
)

REM Priority 8: Check common alternative locations
if exist "%~dp0..\..\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe" (
    set "CLI=%~dp0..\..\Stm32.UsbDfu.Cli\bin\Debug\net48\dfu.exe"
    echo [INFO] Using CLI from alternate structure: %CLI%
    goto :CLI_FOUND
)

REM Not found anywhere
echo.
echo ============================================================================
echo ERROR: Could not find dfu.exe
echo ============================================================================
echo.
echo Searched in:
echo   - Current directory
echo   - Parent directory
echo   - ../../src/Stm32.UsbDfu.Cli/bin/Debug/net48/
echo   - ../../src/Stm32.UsbDfu.Cli/bin/Release/net48/
echo   - ../../src/Stm32.UsbDfu.Cli/bin/Debug/net8.0/
echo   - ../../src/Stm32.UsbDfu.Cli/bin/Release/net8.0/
echo   - PATH environment variable
echo   - Alternate project structures
echo.
echo Solutions:
echo   1. Build the Stm32.UsbDfu.Cli project first
echo   2. Set DFU_CLI_PATH environment variable to dfu.exe location
echo   3. Add dfu.exe directory to your PATH
echo   4. Copy dfu.exe to the test directory
echo.
echo Example:
echo   set DFU_CLI_PATH=C:\path\to\dfu.exe
echo   %~nx0
echo.
exit /b 1

:CLI_FOUND
REM Verify the executable actually works
"%CLI%" --version >nul 2>&1
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo ============================================================================
    echo WARNING: Found dfu.exe but it failed to execute
    echo ============================================================================
    echo.
    echo Location: %CLI%
    echo.
    echo This might be due to:
    echo   - Missing .NET runtime
    echo   - Corrupted build
    echo   - File permissions issue
    echo.
    exit /b 1
)

echo [INFO] CLI executable verified successfully
echo.
exit /b 0
