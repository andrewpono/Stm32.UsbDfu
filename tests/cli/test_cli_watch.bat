@echo off
REM ============================================================================
REM Test script for WATCH operation - Interactive monitoring
REM Monitors device arrival/removal events
REM ============================================================================

setlocal enabledelayedexpansion

REM Find dfu.exe using common detection logic
call "%~dp0find_cli.bat"
if !ERRORLEVEL! NEQ 0 exit /b 1

echo ============================================================================
echo STM32 USB DFU CLI - Watch Operation Tests
echo ============================================================================
echo.
echo This tests the watch command which monitors device arrival/removal.
echo.
echo You will be able to:
echo   - See device arrival events (when you plug in a device)
echo   - See device removal events (when you unplug a device)
echo   - Test different polling intervals
echo   - Test VID/PID filtering
echo   - Test backend selection
echo.
echo Each test runs for 30 seconds. You can plug/unplug devices during this time.
echo Press Ctrl+C at any time to stop a test early.
echo.
echo Press any key to start...
pause >nul

REM ============================================================================
REM Test: Basic watch with default settings
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 1] Basic watch (default settings - 1 second interval)
echo ============================================================================
echo Try unplugging and replugging your DFU device during this 30-second test.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 1 completed
pause

REM ============================================================================
REM Test: Watch with fast polling (250ms)
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 2] Watch with fast polling (250ms interval)
echo ============================================================================
echo This will poll every 250ms for faster device detection.
echo Try unplugging and replugging your device.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --interval-ms 250
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 2 completed
pause

REM ============================================================================
REM Test: Watch with slow polling (5000ms)
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 3] Watch with slow polling (5 second interval)
echo ============================================================================
echo This will poll every 5 seconds (slower updates).
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --interval-ms 5000
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 3 completed
pause

REM ============================================================================
REM Test: Watch without probing on arrival
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 4] Watch without device probing (faster, less info)
echo ============================================================================
echo This skips probing product/serial strings for faster detection.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --interval-ms 1000 --probe-on-arrival false
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 4 completed
pause

REM ============================================================================
REM Test: Watch with specific VID/PID
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 5] Watch with explicit VID/PID filtering (0x0483/0xDF11)
echo ============================================================================
echo This will only show STM32 DFU devices.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --vid 0x0483 --pid 0xdf11
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 5 completed
pause

REM ============================================================================
REM Test: Watch without filtering
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 6] Watch without VID/PID filtering (show all DFU devices)
echo ============================================================================
echo This will show ALL DFU-capable devices, not just STM32.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --no-filter
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 6 completed
pause

REM ============================================================================
REM Test: Watch with specific backends
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 7] Watch with WinUSB backend only
echo ============================================================================
echo This will only detect devices via WinUSB.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --backends winusb
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 7 completed
pause

REM ============================================================================
REM Test: Watch with multiple backends
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 8] Watch with multiple backends (WinUSB and LibUsb)
echo ============================================================================
echo This will detect devices via WinUSB or LibUsb.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --backends "winusb|libusb"
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 8 completed
pause

REM ============================================================================
REM Test: Watch with all backends
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 9] Watch with all backends enabled
echo ============================================================================
echo This will detect devices via any available backend.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

start /b "" "%CLI%" watch --backends all
timeout /t 30 /nobreak
taskkill /f /im dfu.exe >nul 2>&1

echo.
echo [INFO] Test 9 completed
pause

REM ============================================================================
REM Test: Continuous watch (manual stop)
REM ============================================================================
echo.
echo ============================================================================
echo [TEST 10] Continuous watch (press Ctrl+C to stop)
echo ============================================================================
echo This will run until you manually press Ctrl+C.
echo Starting in 3 seconds...
timeout /t 3 /nobreak >nul
echo.

"%CLI%" watch

echo.
echo [INFO] Test 10 completed (manually stopped)

echo.
echo ============================================================================
echo Watch operation tests completed
echo ============================================================================
echo.
echo Summary:
echo - Tested different polling intervals (250ms, 1000ms, 5000ms)
echo - Tested with and without device probing
echo - Tested VID/PID filtering options
echo - Tested different backend configurations
echo - Tested continuous monitoring mode
echo.
echo All watch tests completed successfully.
echo ============================================================================
