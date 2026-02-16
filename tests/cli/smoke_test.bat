@echo off
REM ============================================================================
REM Quick Smoke Test for STM32 DFU USB CLI
REM Fast verification that CLI is working correctly
REM Non-destructive - safe to run anytime
REM ============================================================================

setlocal enabledelayedexpansion
REM Find dfu.exe using common detection logic
call "%~dp0find_cli.bat"
if !ERRORLEVEL! NEQ 0 exit /b 1

echo ============================================================================
echo STM32 DFU USB CLI - Quick Smoke Test
echo ============================================================================
echo.
echo This is a fast, non-destructive verification that the CLI is working.
echo Takes approximately 30 seconds to complete.
echo.

REM ============================================================================
REM Test 1: Version
REM ============================================================================
echo [1/7] Checking version...
"%CLI%" --version >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo       [OK] Version command works
) else (
    echo       [X] Version command failed
    goto :FAIL
)

REM ============================================================================
REM Test 2: Help
REM ============================================================================
echo [2/7] Checking help...
"%CLI%" --help >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo       [OK] Help command works
) else (
    echo       [X] Help command failed
    goto :FAIL
)

REM ============================================================================
REM Test 3: List devices
REM ============================================================================
echo [3/7] Listing DFU devices...
"%CLI%" list >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo       [OK] List command works
    
    REM Show actual device list
    echo.
    echo       Devices found:
    echo       ----------------------------------------
    "%CLI%" list
    echo       ----------------------------------------
    echo.
) else (
    echo       [X] List command failed
    goto :FAIL
)

REM ============================================================================
REM Test 4: Get device info
REM ============================================================================
echo [4/7] Getting device info (--index 0)...
"%CLI%" info --index 0 >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo       [OK] Info command works
) else (
    echo       [!] Info command failed - is a device connected?
    goto :NODEVICE
)

REM ============================================================================
REM Test 5: List memory regions
REM ============================================================================
echo [5/7] Listing memory regions...
"%CLI%" regions --index 0 >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo       [OK] Regions command works
) else (
    echo       [!] Regions command failed
    goto :NODEVICE
)

REM ============================================================================
REM Test 6: Show memory layout
REM ============================================================================
echo [6/7] Showing memory layout...
"%CLI%" layout --index 0 >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo       [OK] Layout command works
) else (
    echo       [!] Layout command failed
    goto :NODEVICE
)

REM ============================================================================
REM Test 7: Read small amount (256 bytes)
REM ============================================================================
echo [7/7] Testing read operation (256 bytes)...
if not exist "testoutput" mkdir "testoutput" >nul 2>&1
"%CLI%" read --index 0 --addr 0x08000000 --len 256 --out "testoutput\smoke_test.bin" >nul 2>&1
if !ERRORLEVEL! EQU 0 (
    echo       [OK] Read command works
    if exist "testoutput\smoke_test.bin" (
        echo       [OK] Output file created successfully
        del "testoutput\smoke_test.bin" >nul 2>&1
    )
) else (
    echo       [!] Read command failed
    goto :NODEVICE
)

REM ============================================================================
REM Success
REM ============================================================================
echo.
echo ============================================================================
echo [OK] ALL SMOKE TESTS PASSED!
echo ============================================================================
echo.
echo The CLI is working correctly and a DFU device is responding.
echo You can now run the comprehensive test suite.
echo.
echo Next steps:
echo   - Run RUN_TESTS.bat for menu-driven testing
echo   - Run test_cli_main.bat for comprehensive non-destructive tests
echo   - Run individual test scripts as needed
echo.
exit /b 0

:NODEVICE
echo.
echo ============================================================================
echo [!] PARTIAL SUCCESS
echo ============================================================================
echo.
echo The CLI executable works, but device communication failed.
echo.
echo Possible issues:
echo   - No DFU device is connected
echo   - Device is not in DFU mode
echo   - USB drivers not installed correctly
echo   - Device permissions issue
echo.
echo Recommendations:
echo   1. Ensure a device is connected
echo   2. Verify the device is in DFU mode (check with 'list' command)
echo   3. Try running as Administrator
echo   4. Check USB drivers (WinUSB, STTub30, or libusb)
echo.
exit /b 2

:FAIL
echo.
echo ============================================================================
echo [X] SMOKE TEST FAILED!
echo ============================================================================
echo.
echo The CLI is not working correctly.
echo.
echo Possible issues:
echo   - CLI executable is corrupted
echo   - Missing dependencies (.NET runtime)
echo   - Incompatible platform
echo.
echo Recommendations:
echo   1. Re-download the CLI executable
echo   2. Verify .NET Framework 4.8 or .NET 8.0 is installed
echo   3. Check Windows Event Viewer for error details
echo   4. Try running as Administrator
echo.
exit /b 1
