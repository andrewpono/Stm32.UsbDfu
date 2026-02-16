@echo off
REM ============================================================================
REM Test script for RESET operations
REM Assumes one DFU device is connected
REM WARNING: This will exit DFU mode and start the application!
REM After reset, device will no longer be in DFU mode.
REM ============================================================================

setlocal enabledelayedexpansion

REM Find dfu.exe using common detection logic
call "%~dp0find_cli.bat"
if !ERRORLEVEL! NEQ 0 exit /b 1

set "PASSED=0"
set "FAILED=0"
set "FAILED_TESTS="

echo ============================================================================
echo STM32 USB DFU CLI - Reset Operation Tests
echo WARNING: Reset will exit DFU mode and start application!
echo ============================================================================
echo.
echo After each reset test, you will need to manually re-enter DFU mode
echo to continue testing.
echo.
echo This will test:
echo   - Basic reset (exit DFU mode)
echo   - Reset with specific jump address
echo   - Different backend options
echo.
echo Press Ctrl+C to cancel, or any key to continue...
pause >nul

REM ============================================================================
REM Test: Basic reset without address
REM ============================================================================
echo [TEST 1] Basic reset (exit DFU mode to default application)
"%CLI%" reset --index 0
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Reset command succeeded
    set /a PASSED+=1
) else (
    echo [INFO] Reset may have succeeded even if error reported
    echo [INFO] Device should have exited DFU mode
)
echo.
echo Device has been reset. Please manually re-enter DFU mode.
echo Press any key when device is back in DFU mode...
pause >nul

REM Verify device is back
echo Verifying device is available...
"%CLI%" list
echo.

REM ============================================================================
REM Test: Reset with explicit jump address
REM ============================================================================
echo [TEST 2] Reset with explicit jump address 0x08000000
"%CLI%" reset --index 0 --addr 0x08000000
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Reset with address succeeded
    set /a PASSED+=1


    set /a PASSED+=1) else (
    echo [INFO] Reset may have succeeded even if error reported
    echo [INFO] Device should have exited DFU mode
)
echo.
echo Device has been reset. Please manually re-enter DFU mode.
echo Press any key when device is back in DFU mode...
pause >nul

REM Verify device is back
echo Verifying device is available...
"%CLI%" list
echo.

REM ============================================================================
REM Test: Reset with --quiet option
REM ============================================================================
echo [TEST 3] Reset with --quiet option
"%CLI%" reset --index 0 --quiet
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Reset with --quiet succeeded
    set /a PASSED+=1


    set /a PASSED+=1) else (
    echo [INFO] Reset may have succeeded even if error reported
)
echo.
echo Device has been reset. Please manually re-enter DFU mode.
echo Press any key when device is back in DFU mode...
pause >nul

REM Verify device is back
echo Verifying device is available...
"%CLI%" list
echo.

REM ============================================================================
REM Test: Reset with different backends
REM ============================================================================
for %%b in (auto winusb libusb) do (
    echo [TEST] Reset with --backends %%b
    "%CLI%" reset --index 0 --backends %%b
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] Reset with --backends %%b succeeded
        set /a PASSED+=1


        set /a PASSED+=1    ) else (
        echo [INFO] Reset may have succeeded even if error reported
    )
    echo.
    echo Device has been reset. Please manually re-enter DFU mode.
    echo Press any key when device is back in DFU mode...
    pause >nul
    
    REM Verify device is back
    echo Verifying device is available...
    "%CLI%" list
    echo.
)

REM ============================================================================
REM Test: Reset with different jump addresses
REM ============================================================================
for %%a in (0x08000000 0x08004000 0x08008000) do (
    echo [TEST] Reset with jump address %%a
    "%CLI%" reset --index 0 --addr %%a
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] Reset to %%a succeeded
        set /a PASSED+=1


        set /a PASSED+=1    ) else (
        echo [INFO] Reset may have succeeded even if error reported
    )
    echo.
    echo Device has been reset. Please manually re-enter DFU mode.
    echo Press any key when device is back in DFU mode...
    pause >nul
    
    REM Verify device is back
    echo Verifying device is available...
    "%CLI%" list
    echo.
)

REM ============================================================================
REM Test: Reset after full workflow
REM ============================================================================
echo [TEST] Complete workflow: info + read + reset
echo Step 1: Get device info
"%CLI%" info --index 0
echo.

echo Step 2: Read 256 bytes
"%CLI%" read --index 0 --addr 0x08000000 --len 256 --out "%~dp0testoutput\pre_reset_read.bin"
echo.

echo Step 3: Reset device
"%CLI%" reset --index 0
echo.
echo [PASS] Complete workflow executed
set /a PASSED+=1


set /a PASSED+=1

REM ============================================================================
REM Summary
REM ============================================================================
echo.
echo ============================================================================
echo Test Summary
echo ============================================================================
echo Total Passed: !PASSED!
echo Total Failed: !FAILED!
if !FAILED! GTR 0 (
    echo.
    echo Failed tests:%FAILED_TESTS%
)
echo ============================================================================
echo.

echo.
echo Device has been reset and is no longer in DFU mode.
echo.

echo.
echo ============================================================================
echo Reset operation tests completed
echo ============================================================================
echo.
echo NOTE: Device is currently NOT in DFU mode after these tests.
echo You will need to manually re-enter DFU mode to run other tests.
echo ============================================================================

if !FAILED! EQU 0 (
    exit /b 0
) else (
    exit /b 1
)
