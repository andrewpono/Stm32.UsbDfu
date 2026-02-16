@echo off
REM ============================================================================
REM Master Test Runner for STM32 USB DFU CLI
REM Provides menu-driven access to all test suites
REM ============================================================================

setlocal
set "TESTDIR=%~dp0"

REM Verify that find_cli.bat helper exists
if not exist "%TESTDIR%find_cli.bat" (
    echo ERROR: find_cli.bat not found in %TESTDIR%
    echo This file is required for locating dfu.exe
    echo Please ensure all test files are in the same directory.
    pause
    exit /b 1
)

:MENU
cls
echo ============================================================================
echo STM32 DFU USB CLI - Master Test Suite
echo ============================================================================
echo.
echo Test Suites Available:
echo.
echo   NON-DESTRUCTIVE TESTS:
echo   1. Main Test Suite       - Comprehensive non-destructive tests
echo                              (list, info, read, regions, layout, help)
echo   2. Watch Tests           - Device monitoring tests (interactive)
echo.
echo   DESTRUCTIVE TESTS (WARNING - MODIFIES DEVICE):
echo   3. Destructive Tests     - Combined write, erase, erase-all, update
echo   4. Reset Tests           - DFU mode exit tests
echo   5. Unlock Tests          - Read protection removal (HIGHLY DESTRUCTIVE)
echo.
echo   COMBINED OPTIONS:
echo   6. Run All Non-Destructive Tests
echo   7. Run All Tests (including destructive - USE WITH CAUTION!)
echo.
echo   0. Exit
echo.
echo ============================================================================
echo.
set /p CHOICE="Enter your choice (0-7): "

if "%CHOICE%"=="0" goto :EOF
if "%CHOICE%"=="1" goto :MAIN
if "%CHOICE%"=="2" goto :WATCH
if "%CHOICE%"=="3" goto :DESTRUCTIVE
if "%CHOICE%"=="4" goto :RESET
if "%CHOICE%"=="5" goto :UNLOCK
if "%CHOICE%"=="6" goto :NONDESTRUCTIVE
if "%CHOICE%"=="7" goto :ALLTESTS

echo Invalid choice. Please try again.
timeout /t 2 >nul
goto :MENU

:MAIN
cls
echo ============================================================================
echo Running Main Test Suite (Non-Destructive)
echo ============================================================================
echo.
call "%TESTDIR%test_cli_main.bat"
echo.
echo Press any key to return to menu...
pause >nul
goto :MENU

:WATCH
cls
echo ============================================================================
echo Running Watch Tests (Interactive)
echo ============================================================================
echo.
call "%TESTDIR%test_cli_watch.bat"
echo.
echo Press any key to return to menu...
pause >nul
goto :MENU

:DESTRUCTIVE
cls
echo ============================================================================
echo Running Destructive Tests (COMBINED)
echo ============================================================================
echo.
echo WARNING: This will write, erase, and update device flash memory!
echo.
set /p CONFIRM="Type YES to continue: "
if /i not "%CONFIRM%"=="YES" (
    echo Cancelled.
    timeout /t 2 >nul
    goto :MENU
)
call "%TESTDIR%test_cli_destructive.bat"
echo.
echo Press any key to return to menu...
pause >nul
goto :MENU

:RESET
cls
echo ============================================================================
echo Running Reset Tests
echo ============================================================================
echo.
echo WARNING: This will exit DFU mode and start the application!
echo You will need to manually re-enter DFU mode after each test.
echo.
set /p CONFIRM="Type YES to continue: "
if /i not "%CONFIRM%"=="YES" (
    echo Cancelled.
    timeout /t 2 >nul
    goto :MENU
)
call "%TESTDIR%test_cli_reset.bat"
echo.
echo Press any key to return to menu...
pause >nul
goto :MENU

:UNLOCK
cls
echo ============================================================================
echo Running Unlock Tests (HIGHLY DESTRUCTIVE)
echo ============================================================================
echo.
echo WARNING: This will:
echo   - Perform mass erase multiple times
echo   - Remove read-out protection
echo   - Reset the device after each operation
echo.
set /p CONFIRM="Type YES ERASE EVERYTHING to continue: "
if /i not "%CONFIRM%"=="YES ERASE EVERYTHING" (
    echo Cancelled.
    timeout /t 2 >nul
    goto :MENU
)
call "%TESTDIR%test_cli_unlock.bat"
echo.
echo Press any key to return to menu...
pause >nul
goto :MENU

:NONDESTRUCTIVE
cls
echo ============================================================================
echo Running All Non-Destructive Tests
echo ============================================================================
echo.
echo This will run:
echo   1. Main Test Suite
echo   2. Watch Tests (shortened - you can skip by pressing Ctrl+C)
echo.
echo Press Ctrl+C to cancel, or any key to continue...
pause >nul

echo.
echo ============================================================================
echo [1/2] Running Main Test Suite...
echo ============================================================================
call "%TESTDIR%test_cli_main.bat"

echo.
echo ============================================================================
echo [2/2] Watch Tests
echo ============================================================================
echo Watch tests are interactive. Run test #2 separately for full testing.
echo Skipping in combined mode.

echo.
echo ============================================================================
echo All Non-Destructive Tests Completed
echo ============================================================================
echo.
echo Press any key to return to menu...
pause >nul
goto :MENU

:ALLTESTS
cls
echo ============================================================================
echo Running ALL Tests (INCLUDING DESTRUCTIVE)
echo ============================================================================
echo.
echo WARNING: This will run ALL test suites including:
echo   - Flash write operations
echo   - Flash erase operations
echo   - Full flash erase operations
echo   - Firmware updates
echo   - Device resets
echo   - Read protection removal
echo.
echo THIS WILL COMPLETELY ERASE AND REPROGRAM YOUR DEVICE MULTIPLE TIMES!
echo.
set /p CONFIRM="Type DESTROY EVERYTHING to continue: "
if /i not "%CONFIRM%"=="DESTROY EVERYTHING" (
    echo Cancelled.
    timeout /t 2 >nul
    goto :MENU
)

echo.
echo ============================================================================
echo [1/5] Running Main Test Suite...
echo ============================================================================
call "%TESTDIR%test_cli_main.bat"

echo.
echo ============================================================================
echo [2/5] Running Destructive Tests...
echo ============================================================================
call "%TESTDIR%test_cli_destructive.bat"

echo.
echo ============================================================================
echo [3/5] Skipping Reset Tests (requires manual intervention)...
echo ============================================================================
echo Reset tests skipped in automated mode. Run separately if needed.

echo.
echo ============================================================================
echo [4/5] Skipping Unlock Tests (highly destructive)...
echo ============================================================================
echo Unlock tests skipped in automated mode. Run separately if needed.

echo.
echo ============================================================================
echo [5/5] Skipping Watch Tests (interactive)...
echo ============================================================================
echo Watch tests skipped in automated mode. Run separately if needed.

echo.
echo ============================================================================
echo All Automated Tests Completed
echo ============================================================================
echo.
echo Note: Some tests (reset, unlock, watch) were skipped as they require
echo manual intervention or are extremely destructive.
echo.
echo Press any key to return to menu...
pause >nul
goto :MENU

:EOF
echo.
echo Exiting test suite.
exit /b 0
