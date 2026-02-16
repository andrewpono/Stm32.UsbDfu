@echo off
REM ============================================================================
REM Setup Verification Script
REM Checks that test environment is properly configured
REM ============================================================================

echo ============================================================================
echo STM32 USB DFU CLI - Test Setup Verification
echo ============================================================================
echo.

set "ERRORS=0"

REM Check 1: find_cli.bat exists
echo [CHECK 1/5] Checking for find_cli.bat...
if exist "%~dp0find_cli.bat" (
    echo [OK] find_cli.bat found
) else (
    echo [ERROR] find_cli.bat not found
    echo         This file is required for all tests
    set /a ERRORS+=1
)
echo.

REM Check 2: Test scripts exist
echo [CHECK 2/5] Checking for test scripts...
set MISSING_SCRIPTS=0
for %%f in (RUN_TESTS.bat smoke_test.bat test_cli_main.bat test_cli_destructive.bat) do (
    if not exist "%~dp0%%f" (
        echo [ERROR] Missing: %%f
        set /a MISSING_SCRIPTS+=1
    )
)
if %MISSING_SCRIPTS% EQU 0 (
    echo [OK] All required test scripts found
) else (
    echo [ERROR] %MISSING_SCRIPTS% test script(s) missing
    set /a ERRORS+=1
)
echo.

REM Check 3: Can find dfu.exe
echo [CHECK 3/5] Checking for dfu.exe...
call "%~dp0find_cli.bat" >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo [OK] dfu.exe found at: %CLI%
) else (
    echo [ERROR] Could not find dfu.exe
    echo         Build the Stm32.DfuUsb.Cli project first, or
    echo         Set DFU_CLI_PATH environment variable
    set /a ERRORS+=1
)
echo.

REM Check 4: dfu.exe is functional
if defined CLI (
    echo [CHECK 4/5] Checking if dfu.exe works...
    "%CLI%" --version >nul 2>&1
    if !ERRORLEVEL! EQU 0 (
        echo [OK] dfu.exe executes successfully
        "%CLI%" --version
    ) else (
        echo [ERROR] dfu.exe exists but fails to execute
        echo         Check .NET runtime installation
        set /a ERRORS+=1
    )
    echo.
) else (
    echo [CHECK 4/5] Skipped (dfu.exe not found)
    echo.
)

REM Check 5: Device detection
if defined CLI (
    echo [CHECK 5/5] Checking for DFU devices...
    "%CLI%" list >nul 2>&1
    if !ERRORLEVEL! EQU 0 (
        echo [OK] Device enumeration works
        echo.
        echo Connected devices:
        "%CLI%" list
    ) else (
        echo [WARNING] Device enumeration failed
        echo           This might be normal if no device is connected
        echo           or if USB drivers are not installed
    )
    echo.
) else (
    echo [CHECK 5/5] Skipped (dfu.exe not found)
    echo.
)

REM Summary
echo ============================================================================
echo Setup Verification Summary
echo ============================================================================
echo.

if %ERRORS% EQU 0 (
    echo [SUCCESS] All checks passed!
    echo.
    echo You can now run tests:
    echo   - Quick test:    smoke_test.bat
    echo   - Menu system:   RUN_TESTS.bat
    echo   - Full suite:    test_cli_main.bat
    echo.
    exit /b 0
) else (
    echo [FAILED] %ERRORS% error(s) found
    echo.
    echo Please fix the errors above before running tests.
    echo See README_SETUP.md for troubleshooting guidance.
    echo.
    exit /b 1
)
