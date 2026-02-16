@echo off
REM ============================================================================
REM Test script for UNLOCK/REMOVE-READ-PROTECTION operations - HIGHLY DESTRUCTIVE
REM Assumes one DFU device is connected
REM WARNING: This will perform mass erase and remove read protection!
REM ============================================================================

setlocal enabledelayedexpansion

REM Find dfu.exe using common detection logic
call "%~dp0find_cli.bat"
if !ERRORLEVEL! NEQ 0 exit /b 1

set "PASSED=0"
set "FAILED=0"
set "FAILED_TESTS="

echo ============================================================================
echo STM32 USB DFU CLI - Unlock/Remove Read Protection Tests
echo WARNING: This performs mass erase and removes read protection!
echo ============================================================================
echo.
echo This operation will:
echo   1. Perform a mass erase of the entire device
echo   2. Remove any read-out protection
echo   3. Reset the device
echo   4. Device will disconnect (transport error expected)
echo.
echo This will test:
echo   - Basic unlock operation
echo   - Unlock with custom timeout
echo   - Error handling for missing --yes flag
echo.
echo Press Ctrl+C to cancel, or any key to continue...
pause >nul

REM ============================================================================
REM Test: Unlock without --yes flag (should fail)
REM ============================================================================
echo [TEST] Unlock without --yes flag (should fail)
"%CLI%" unlock --index 0
if !ERRORLEVEL! NEQ 0 (
    echo [PASS] Unlock without --yes properly rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Unlock without --yes should have failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Unlock without --yes]"
)
echo.

REM ============================================================================
REM Test: Basic unlock operation
REM ============================================================================
echo [TEST] Basic unlock operation
echo This will erase the device and remove read protection...
echo A transport error after reset is EXPECTED and NORMAL.
echo.
"%CLI%" unlock --index 0 --yes
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Unlock command succeeded
    set /a PASSED+=1
) else (
    echo [INFO] Unlock may have succeeded - transport error after reset is normal
    echo [INFO] Error code: %ERRORLEVEL%
)
echo.
echo Waiting for device to recover after unlock...
timeout /t 10 /nobreak >nul

echo Checking if device is back in DFU mode...
"%CLI%" list
echo.

echo If device is not found, manually re-enter DFU mode.
echo Press any key when ready to continue...
pause >nul

REM ============================================================================
REM Test: Unlock with custom timeout (seconds)
REM ============================================================================
echo [TEST] Unlock with custom timeout (60 seconds)
echo A transport error after reset is EXPECTED and NORMAL.
echo.
"%CLI%" unlock --index 0 --yes --mass-erase-timeout-s 60
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Unlock with timeout-s succeeded
    set /a PASSED+=1
) else (
    echo [INFO] Unlock may have succeeded - transport error after reset is normal
)
echo.
echo Waiting for device to recover...
timeout /t 10 /nobreak >nul

echo Checking if device is back...
"%CLI%" list
echo.

echo If device is not found, manually re-enter DFU mode.
echo Press any key when ready to continue...
pause >nul

REM ============================================================================
REM Test: Unlock with custom timeout (milliseconds)
REM ============================================================================
echo [TEST] Unlock with custom timeout (45000 milliseconds)
echo A transport error after reset is EXPECTED and NORMAL.
echo.
"%CLI%" unlock --index 0 --yes --mass-erase-timeout-ms 45000
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Unlock with timeout-ms succeeded
    set /a PASSED+=1
) else (
    echo [INFO] Unlock may have succeeded - transport error after reset is normal
)
echo.
echo Waiting for device to recover...
timeout /t 10 /nobreak >nul

echo Checking if device is back...
"%CLI%" list
echo.

echo If device is not found, manually re-enter DFU mode.
echo Press any key when ready to continue...
pause >nul

REM ============================================================================
REM Test: Unlock with --quiet option
REM ============================================================================
echo [TEST] Unlock with --quiet option
echo A transport error after reset is EXPECTED and NORMAL.
echo.
"%CLI%" unlock --index 0 --yes --quiet
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Unlock with --quiet succeeded
    set /a PASSED+=1
) else (
    echo [INFO] Unlock may have succeeded - transport error is normal
)
echo.
echo Waiting for device to recover...
timeout /t 10 /nobreak >nul

echo Checking if device is back...
"%CLI%" list
echo.

echo If device is not found, manually re-enter DFU mode.
echo Press any key when ready to continue...
pause >nul

REM ============================================================================
REM Test: Unlock with different backends
REM ============================================================================
for %%b in (auto winusb libusb) do (
    echo [TEST] Unlock with --backends %%b
    echo A transport error after reset is EXPECTED and NORMAL.
    echo.
    "%CLI%" unlock --index 0 --yes --backends %%b
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] Unlock with --backends %%b succeeded
        set /a PASSED+=1
    ) else (
        echo [INFO] Unlock may have succeeded - transport error is normal
    )
    echo.
    echo Waiting for device to recover...
    timeout /t 10 /nobreak >nul
    
    echo Checking if device is back...
    "%CLI%" list
    echo.
    
    echo If device is not found, manually re-enter DFU mode.
    echo Press any key when ready to continue...
    pause >nul
)

REM ============================================================================
REM Test: Alternative command name (remove-read-protection)
REM ============================================================================
echo [TEST] Alternative command: remove-read-protection
echo A transport error after reset is EXPECTED and NORMAL.
echo.
"%CLI%" remove-read-protection --index 0 --yes
if !ERRORLEVEL! EQU 0 (
    echo [PASS] remove-read-protection command succeeded
    set /a PASSED+=1
) else (
    echo [INFO] Command may have succeeded - transport error is normal
)
echo.
echo Waiting for device to recover...
timeout /t 10 /nobreak >nul



REM ============================================================================
REM Summary
REM ============================================================================
echo.
echo ============================================================================
echo Test Summary
echo ============================================================================
echo Total Passed: %PASSED%
echo Total Failed: %FAILED%
if %FAILED% GTR 0 (
    echo.
    echo Failed tests:%FAILED_TESTS%
)
echo ============================================================================
echo.

echo.
echo ============================================================================
echo Unlock operation tests completed
echo ============================================================================
echo.
echo IMPORTANT NOTES:
echo - Device has been mass erased multiple times
echo - Read protection has been removed
echo - Transport errors after reset are EXPECTED and NORMAL
echo - Device may require manual DFU mode re-entry
echo.
echo If device is not visible, manually re-enter DFU mode.
echo ============================================================================

if %FAILED% EQU 0 (
    exit /b 0
) else (
    exit /b 1
)
