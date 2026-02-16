@echo off
REM ============================================================================
REM Main test script for Stm32.UsbDfu.Cli - Non-destructive tests
REM Assumes one DFU device is connected
REM ============================================================================

setlocal enabledelayedexpansion

REM Find dfu.exe using common detection logic
call "%~dp0find_cli.bat"
if !ERRORLEVEL! NEQ 0 exit /b 1

set "TESTDIR=%~dp0testoutput"
set "PASSED=0"
set "FAILED=0"
set "FAILED_TESTS="

REM Create output directory
if not exist "%TESTDIR%" mkdir "%TESTDIR%"

echo ============================================================================
echo STM32 USB DFU CLI - Main Test Suite
echo ============================================================================
echo.

REM ============================================================================
REM Test: Version information
REM ============================================================================
echo [TEST] Version information
"%CLI%" --version
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Version command succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Version command failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Version]"
)
echo.

REM ============================================================================
REM Test: Help output
REM ============================================================================
echo [TEST] Help output
"%CLI%" --help
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Help command succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Help command failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Help]"
)
echo.

REM ============================================================================
REM Test: Command-specific help for all commands
REM ============================================================================
for %%c in (list info read write erase erase-all update reset regions layout unlock watch) do (
    echo [TEST] Help for command: %%c
    "%CLI%" %%c --help
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] Help for %%c succeeded
        set /a PASSED+=1
    ) else (
        echo [FAIL] Help for %%c failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [Help for %%c]"
    )
    echo.
)

REM ============================================================================
REM Test: List devices with default settings
REM ============================================================================
echo [TEST] List devices (default settings)
"%CLI%" list
if !ERRORLEVEL! EQU 0 (
    echo [PASS] List command succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] List command failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [List]"
)
echo.

REM ============================================================================
REM Test: List devices with probing enabled explicitly
REM ============================================================================
echo [TEST] List devices with --probe true
"%CLI%" list --probe true
if !ERRORLEVEL! EQU 0 (
    echo [PASS] List with --probe true succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] List with --probe true failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [List w/probe true]"
)
echo.

REM ============================================================================
REM Test: List devices without probing
REM ============================================================================
echo [TEST] List devices with --no-probe
"%CLI%" list --no-probe
if !ERRORLEVEL! EQU 0 (
    echo [PASS] List with --no-probe succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] List with --no-probe failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [List w/no-probe]"
)
echo.

REM ============================================================================
REM Test: List devices with explicit VID/PID
REM ============================================================================
echo [TEST] List devices with --vid 0x0483 --pid 0xdf11
"%CLI%" list --vid 0x0483 --pid 0xdf11
if !ERRORLEVEL! EQU 0 (
    echo [PASS] List with VID/PID succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] List with VID/PID failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [List w/VID/PID]"
)
echo.

REM ============================================================================
REM Test: List devices with no filtering
REM ============================================================================
echo [TEST] List devices with --no-filter
"%CLI%" list --no-filter
if !ERRORLEVEL! EQU 0 (
    echo [PASS] List with --no-filter succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] List with --no-filter failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [List w/no-filter]"
)
echo.

REM ============================================================================
REM Test: List devices with --all option
REM ============================================================================
echo [TEST] List devices with --all
"%CLI%" list --all
if !ERRORLEVEL! EQU 0 (
    echo [PASS] List with --all succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] List with --all failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [List w/all]"
)
echo.

REM ============================================================================
REM Test: List devices with different backend masks
REM ============================================================================
for %%b in (auto all winusb sttub30 libusb "winusb|sttub30" "winusb,libusb") do (
    echo [TEST] List devices with --backends %%b
    "%CLI%" list --backends %%b
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] List with --backends %%b succeeded
        set /a PASSED+=1
    ) else (
        echo [FAIL] List with --backends %%b failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [List w/backends %%b]"
    )
    echo.
)

REM ============================================================================
REM Test: Device info using --index
REM ============================================================================
echo [TEST] Device info with --index 0
"%CLI%" info --index 0
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Info --index 0 succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Info --index 0 failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Info index 0]"
)
echo.

REM ============================================================================
REM Test: Memory regions listing
REM ============================================================================
echo [TEST] List memory regions
"%CLI%" regions --index 0
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Regions command succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Regions command failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Regions]"
)
echo.

REM ============================================================================
REM Test: Memory regions with unique option
REM ============================================================================
echo [TEST] List unique memory regions
"%CLI%" regions --index 0 --unique
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Regions --unique succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Regions --unique failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Regions unique]"
)
echo.

REM ============================================================================
REM Test: Memory layout (default - all layouts)
REM ============================================================================
echo [TEST] Show memory layout (all)
"%CLI%" layout --index 0
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Layout command succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Layout command failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Layout]"
)
echo.

REM ============================================================================
REM Test: Memory layout with --all-layouts
REM ============================================================================
echo [TEST] Show memory layout with --all-layouts
"%CLI%" layout --index 0 --all-layouts
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Layout --all-layouts succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Layout --all-layouts failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Layout all-layouts]"
)
echo.

REM ============================================================================
REM Test: Memory layout with block details
REM ============================================================================
echo [TEST] Show memory layout with --blocks
"%CLI%" layout --index 0 --blocks
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Layout --blocks succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Layout --blocks failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Layout blocks]"
)
echo.

REM ============================================================================
REM Test: Memory layout with --details (alias)
REM ============================================================================
echo [TEST] Show memory layout with --details
"%CLI%" layout --index 0 --details
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Layout --details succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Layout --details failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Layout details]"
)
echo.

REM ============================================================================
REM Test: Memory layout for specific region
REM ============================================================================
echo [TEST] Show memory layout for "Internal Flash" region
"%CLI%" layout --index 0 --region "Internal Flash"
set LAYOUT_ERR=!ERRORLEVEL!
if !LAYOUT_ERR! EQU 0 (
    echo [PASS] Layout --region succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Layout --region failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Layout --region]"
)
echo.

REM ============================================================================
REM Test: Memory layout with region and blocks
REM ============================================================================
echo [TEST] Show memory layout for region with --blocks
"%CLI%" layout --index 0 --region "Internal Flash" --blocks
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Layout --region --blocks succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Layout --region --blocks failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Layout region blocks]"
)
echo.

REM ============================================================================
REM Test: Read operation (small read from typical flash start)
REM ============================================================================
echo [TEST] Read 256 bytes from 0x08000000
"%CLI%" read --index 0 --addr 0x08000000 --len 256 --out "%TESTDIR%\read_test_256.bin"
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Read 256 bytes succeeded
    set /a PASSED+=1
    if exist "%TESTDIR%\read_test_256.bin" (
        echo [INFO] Output file created
    ) else (
        echo [WARN] Output file not found
    )
) else (
    echo [FAIL] Read 256 bytes failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Read 256 bytes]"
)
echo.

REM ============================================================================
REM Test: Read operation with different sizes
REM ============================================================================
for %%s in (64 128 512 1024 2048) do (
    echo [TEST] Read %%s bytes from 0x08000000
    "%CLI%" read --index 0 --addr 0x08000000 --len %%s --out "%TESTDIR%\read_test_%%s.bin"
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] Read %%s bytes succeeded
        set /a PASSED+=1
    ) else (
        echo [FAIL] Read %%s bytes failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [Read %%s bytes]"
    )
    echo.
)

REM ============================================================================
REM Test: Read with --quiet option
REM ============================================================================
echo [TEST] Read with --quiet option
"%CLI%" read --index 0 --addr 0x08000000 --len 256 --out "%TESTDIR%\read_quiet.bin" --quiet
if !ERRORLEVEL! EQU 0 (
    echo [PASS] Read with --quiet succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Read with --quiet failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Read w/quiet]"
)
echo.

REM ============================================================================
REM Test: Read from different common addresses
REM ============================================================================
for %%a in (0x08000000 0x08000100 0x08001000) do (
    echo [TEST] Read 128 bytes from %%a
    "%CLI%" read --index 0 --addr %%a --len 128 --out "%TESTDIR%\read_from_%%a.bin"
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] Read from %%a succeeded
        set /a PASSED+=1
    ) else (
        echo [FAIL] Read from %%a failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [Read from %%a]"
    )
    echo.
)

REM ============================================================================
REM Test: Commands with different backend options (using --index)
REM ============================================================================
echo.
echo ============================================================================
echo Testing backend options with --index
echo ============================================================================
echo.

for %%b in (auto winusb sttub30 libusb) do (
    echo [TEST] Info with --backends %%b
    "%CLI%" info --index 0 --backends %%b
    set INFO_ERR=!ERRORLEVEL!
    if !INFO_ERR! EQU 0 (
        echo [PASS] Info with --backends %%b succeeded
        set /a PASSED+=1
    ) else (
        echo [FAIL] Info with --backends %%b failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [Info w/backends %%b]"
    )
    echo.
)

REM ============================================================================
REM Test: Invalid command handling
REM ============================================================================
echo [TEST] Invalid command handling
"%CLI%" nonexistent-command
if !ERRORLEVEL! NEQ 0 (
    echo [PASS] Invalid command properly rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Invalid command should have failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Invalid should have]"
)
echo.

REM ============================================================================
REM Test: Missing required arguments
REM ============================================================================
echo [TEST] Read without required --out argument
"%CLI%" read --index 0 --addr 0x08000000 --len 256
if !ERRORLEVEL! NEQ 0 (
    echo [PASS] Missing --out properly caught
    set /a PASSED+=1
) else (
    echo [FAIL] Missing --out should have failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Missing out should have]"
)
echo.

echo [TEST] Read without required --addr argument
"%CLI%" read --index 0 --len 256 --out "%TESTDIR%\test.bin"
if !ERRORLEVEL! NEQ 0 (
    echo [PASS] Missing --addr properly caught
    set /a PASSED+=1
) else (
    echo [FAIL] Missing --addr should have failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Missing addr should have]"
)
echo.

echo [TEST] Read without required --len argument
"%CLI%" read --index 0 --addr 0x08000000 --out "%TESTDIR%\test.bin"
if !ERRORLEVEL! NEQ 0 (
    echo [PASS] Missing --len properly caught
    set /a PASSED+=1
) else (
    echo [FAIL] Missing --len should have failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Missing len should have]"
)
echo.

echo [TEST] Info without --index or --path
"%CLI%" info
if !ERRORLEVEL! NEQ 0 (
    echo [PASS] Missing device selector properly caught
    set /a PASSED+=1
) else (
    echo [FAIL] Missing device selector should have failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Missing device selector sho...]"
)
echo.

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

if %FAILED% EQU 0 (
    echo All tests PASSED!
    exit /b 0
) else (
    echo %FAILED% tests FAILED - see list above
    exit /b 1
)
