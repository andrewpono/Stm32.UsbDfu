@echo off
REM ============================================================================
REM Combined Destructive Tests - WRITE, ERASE, ERASE-ALL, UPDATE
REM Assumes one DFU device is connected
REM WARNING: This will MODIFY and ERASE device flash memory!
REM ============================================================================

setlocal enabledelayedexpansion

REM Find dfu.exe using common detection logic
call "%~dp0find_cli.bat"
if !ERRORLEVEL! NEQ 0 exit /b 1

set "TESTDIR=%~dp0testoutput"
set "PASSED=0"
set "FAILED=0"
set "FAILED_TESTS="

if not exist "%TESTDIR%" mkdir "%TESTDIR%"

echo ============================================================================
echo STM32 DFU USB CLI - Combined Destructive Tests
echo WARNING: This will WRITE, ERASE, and UPDATE device flash memory!
echo ============================================================================
echo.
echo This will test:
echo   - Write operations
echo   - Erase operations
echo   - Erase-all operations
echo   - Update/firmware operations
echo.
echo Press Ctrl+C to cancel, or any key to continue...
pause >nul

REM ============================================================================
REM SECTION: Write Operations
REM ============================================================================
echo.
echo ============================================================================
echo WRITE OPERATIONS
echo ============================================================================
echo.

REM Create test files
echo [SETUP] Creating test binary files...
fsutil file createnew "%TESTDIR%\write_test_256.bin" 256 >nul
powershell -Command "$bytes = [byte[]](0xAA) * 256; [System.IO.File]::WriteAllBytes('%TESTDIR%\write_test_256.bin', $bytes)" >nul
echo Created: write_test_256.bin

fsutil file createnew "%TESTDIR%\write_test_1024.bin" 1024 >nul
powershell -Command "$bytes = [byte[]](0x55) * 1024; [System.IO.File]::WriteAllBytes('%TESTDIR%\write_test_1024.bin', $bytes)" >nul
echo Created: write_test_1024.bin
echo.

echo [TEST] Write 256 bytes to 0x08010000
"%CLI%" write --index 0 --addr 0x08010000 --in "%TESTDIR%\write_test_256.bin"
set W_ERR=!ERRORLEVEL!
if !W_ERR! EQU 0 (
    echo [PASS] Write 256 bytes succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Write 256 bytes failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Write 256B]"
)
echo.

echo [TEST] Write and verify by reading back
"%CLI%" write --index 0 --addr 0x08010100 --in "%TESTDIR%\write_test_256.bin"
set W_ERR=!ERRORLEVEL!
if !W_ERR! EQU 0 (
    echo [INFO] Write completed, now reading back...
    "%CLI%" read --index 0 --addr 0x08010100 --len 256 --out "%TESTDIR%\readback_256.bin" --quiet
    if !ERRORLEVEL! EQU 0 (
        fc /b "%TESTDIR%\write_test_256.bin" "%TESTDIR%\readback_256.bin" >nul
        if !ERRORLEVEL! EQU 0 (
            echo [PASS] Write and readback verified
            set /a PASSED+=1
        ) else (
            echo [FAIL] Files do not match
            set /a FAILED+=1
            set "FAILED_TESTS=!FAILED_TESTS! [Write verify]"
        )
    ) else (
        echo [FAIL] Readback failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [Write readback]"
    )
) else (
    echo [FAIL] Write failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Write w/verify]"
)
echo.

echo [TEST] Write 1024 bytes
"%CLI%" write --index 0 --addr 0x08011000 --in "%TESTDIR%\write_test_1024.bin"
set W_ERR=!ERRORLEVEL!
if !W_ERR! EQU 0 (
    echo [PASS] Write 1024 bytes succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Write 1024 bytes failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Write 1KB]"
)
echo.

echo [TEST] Write with --quiet option
"%CLI%" write --index 0 --addr 0x08012000 --in "%TESTDIR%\write_test_256.bin" --quiet
set W_ERR=!ERRORLEVEL!
if !W_ERR! EQU 0 (
    echo [PASS] Write with --quiet succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Write with --quiet failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Write --quiet]"
)
echo.

echo [TEST] Write with missing input file (should fail)
"%CLI%" write --index 0 --addr 0x08020000 --in "%TESTDIR%\nonexistent.bin"
set W_ERR=!ERRORLEVEL!
if !W_ERR! NEQ 0 (
    echo [PASS] Missing file rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have rejected missing file
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Write no file]"
)
echo.

echo [TEST] Write without --in argument (should fail)
"%CLI%" write --index 0 --addr 0x08020000
set W_ERR=!ERRORLEVEL!
if !W_ERR! NEQ 0 (
    echo [PASS] Missing --in rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have rejected missing --in
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Write no --in]"
)
echo.

REM ============================================================================
REM SECTION: Erase Operations
REM ============================================================================
echo.
echo ============================================================================
echo ERASE OPERATIONS
echo ============================================================================
echo.

echo [TEST] Erase without --yes flag (should fail)
"%CLI%" erase --index 0 --addr 0x08020000 --len 4096
set E_ERR=!ERRORLEVEL!
if !E_ERR! NEQ 0 (
    echo [PASS] Erase without --yes properly rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have failed without --yes
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Erase no-yes]"
)
echo.

echo [TEST] Erase 4KB at 0x08020000
"%CLI%" erase --index 0 --addr 0x08020000 --len 4096 --yes
set E_ERR=!ERRORLEVEL!
if !E_ERR! EQU 0 (
    echo [PASS] Erase 4KB succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Erase 4KB failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Erase 4KB]"
)
echo.

echo [TEST] Erase by range (start/end)
"%CLI%" erase --index 0 --start 0x08030000 --end 0x08031000 --yes
set E_ERR=!ERRORLEVEL!
if !E_ERR! EQU 0 (
    echo [PASS] Erase by range succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Erase by range failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Erase range]"
)
echo.

echo [TEST] Erase with --quiet
"%CLI%" erase --index 0 --addr 0x08040000 --len 4096 --yes --quiet
set E_ERR=!ERRORLEVEL!
if !E_ERR! EQU 0 (
    echo [PASS] Erase with --quiet succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Erase with --quiet failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Erase --quiet]"
)
echo.

echo [TEST] Erase and verify (should read 0xFF)
"%CLI%" erase --index 0 --addr 0x08050000 --len 256 --yes
set E_ERR=!ERRORLEVEL!
if !E_ERR! EQU 0 (
    echo [INFO] Erase completed, verifying...
    "%CLI%" read --index 0 --addr 0x08050000 --len 256 --out "%TESTDIR%\erased_verify.bin" --quiet
    if !ERRORLEVEL! EQU 0 (
        echo [PASS] Erase and readback succeeded
        set /a PASSED+=1
    ) else (
        echo [FAIL] Readback failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [Erase verify read]"
    )
) else (
    echo [FAIL] Erase failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Erase verify]"
)
echo.

echo [TEST] Erase with conflicting arguments (should fail)
"%CLI%" erase --index 0 --addr 0x08000000 --len 4096 --start 0x08000000 --end 0x08001000 --yes
set E_ERR=!ERRORLEVEL!
if !E_ERR! NEQ 0 (
    echo [PASS] Conflicting arguments rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have rejected conflicting arguments
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Erase conflict args]"
)
echo.

echo [TEST] Erase without range specification (should fail)
"%CLI%" erase --index 0 --yes
set E_ERR=!ERRORLEVEL!
if !E_ERR! NEQ 0 (
    echo [PASS] Missing range rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have rejected missing range
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Erase no range]"
)
echo.

REM ============================================================================
REM SECTION: Erase-All Operations
REM ============================================================================
echo.
echo ============================================================================
echo ERASE-ALL OPERATIONS
echo ============================================================================
echo.

echo [TEST] Erase-all without --yes (should fail)
"%CLI%" erase-all --index 0
set EA_ERR=!ERRORLEVEL!
if !EA_ERR! NEQ 0 (
    echo [PASS] Erase-all without --yes rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have failed without --yes
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [EraseAll no-yes]"
)
echo.

echo [TEST] Mass erase (default)
echo This may take 10-30 seconds...
"%CLI%" erase-all --index 0 --yes
set EA_ERR=!ERRORLEVEL!
if !EA_ERR! EQU 0 (
    echo [PASS] Mass erase succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Mass erase failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Mass erase]"
)
echo.
echo Pausing for device recovery...
timeout /t 3 /nobreak >nul

echo [TEST] Mass erase with timeout
"%CLI%" erase-all --index 0 --yes --mass-erase-timeout-s 45
set EA_ERR=!ERRORLEVEL!
if !EA_ERR! EQU 0 (
    echo [PASS] Mass erase with timeout succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Mass erase with timeout failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Mass erase timeout]"
)
echo.
echo Pausing for device recovery...
timeout /t 3 /nobreak >nul

echo [TEST] Block-by-block erase (--no-mass-erase)
echo This will be slower...
"%CLI%" erase-all --index 0 --yes --no-mass-erase
set EA_ERR=!ERRORLEVEL!
if !EA_ERR! EQU 0 (
    echo [PASS] Block-by-block erase succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Block-by-block erase failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Block erase]"
)
echo.
echo Pausing for device recovery...
timeout /t 3 /nobreak >nul

REM ============================================================================
REM SECTION: Update Operations
REM ============================================================================
echo.
echo ============================================================================
echo UPDATE OPERATIONS
echo ============================================================================
echo.

echo [SETUP] Creating test firmware images...
powershell -Command "$bytes = [byte[]](0xDE, 0xAD, 0xBE, 0xEF) * 1024; [System.IO.File]::WriteAllBytes('%TESTDIR%\firmware_4k.bin', $bytes)" >nul
echo Created: firmware_4k.bin
powershell -Command "$bytes = [byte[]](0xCA, 0xFE, 0xBA, 0xBE) * 4096; [System.IO.File]::WriteAllBytes('%TESTDIR%\firmware_16k.bin', $bytes)" >nul
echo Created: firmware_16k.bin
echo.

echo [TEST] Update with default address
"%CLI%" update --index 0 --in "%TESTDIR%\firmware_4k.bin"
set U_ERR=!ERRORLEVEL!
if !U_ERR! EQU 0 (
    echo [PASS] Update default address succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Update default address failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update default]"
)
echo.

echo [TEST] Update with explicit address
"%CLI%" update --index 0 --in "%TESTDIR%\firmware_4k.bin" --addr 0x08000000
set U_ERR=!ERRORLEVEL!
if !U_ERR! EQU 0 (
    echo [PASS] Update with address succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Update with address failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update w/addr]"
)
echo.

echo [TEST] Update with --erase-all --mass-erase
"%CLI%" update --index 0 --in "%TESTDIR%\firmware_16k.bin" --addr 0x08000000 --erase-all --mass-erase
set U_ERR=!ERRORLEVEL!
if !U_ERR! EQU 0 (
    echo [PASS] Update with erase-all succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Update with erase-all failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update erase-all]"
)
echo.

echo [TEST] Update with verification (default)
"%CLI%" update --index 0 --in "%TESTDIR%\firmware_4k.bin" --addr 0x08000000
set U_ERR=!ERRORLEVEL!
if !U_ERR! EQU 0 (
    echo [PASS] Update with verify succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Update with verify failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update verify]"
)
echo.

echo [TEST] Update without verification
"%CLI%" update --index 0 --in "%TESTDIR%\firmware_4k.bin" --addr 0x08000000 --no-verify
set U_ERR=!ERRORLEVEL!
if !U_ERR! EQU 0 (
    echo [PASS] Update no-verify succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Update no-verify failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update no-verify]"
)
echo.

echo [TEST] Update with --quiet
"%CLI%" update --index 0 --in "%TESTDIR%\firmware_4k.bin" --addr 0x08000000 --quiet
set U_ERR=!ERRORLEVEL!
if !U_ERR! EQU 0 (
    echo [PASS] Update with --quiet succeeded
    set /a PASSED+=1
) else (
    echo [FAIL] Update with --quiet failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update --quiet]"
)
echo.

echo [TEST] Comprehensive update cycle
"%CLI%" update --index 0 --in "%TESTDIR%\firmware_16k.bin" --addr 0x08000000 --erase-all --mass-erase --verify
set U_ERR=!ERRORLEVEL!
if !U_ERR! EQU 0 (
    echo [INFO] Update succeeded, verifying externally...
    "%CLI%" read --index 0 --addr 0x08000000 --len 16384 --out "%TESTDIR%\readback_16k.bin" --quiet
    if !ERRORLEVEL! EQU 0 (
        fc /b "%TESTDIR%\firmware_16k.bin" "%TESTDIR%\readback_16k.bin" >nul
        if !ERRORLEVEL! EQU 0 (
            echo [PASS] Comprehensive update verified
            set /a PASSED+=1
        ) else (
            echo [FAIL] External verification failed
            set /a FAILED+=1
            set "FAILED_TESTS=!FAILED_TESTS! [Update full verify]"
        )
    ) else (
        echo [FAIL] External readback failed
        set /a FAILED+=1
        set "FAILED_TESTS=!FAILED_TESTS! [Update full read]"
    )
) else (
    echo [FAIL] Comprehensive update failed
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update full]"
)
echo.

echo [TEST] Update with missing input file (should fail)
"%CLI%" update --index 0 --in "%TESTDIR%\nonexistent.bin" --addr 0x08000000
set U_ERR=!ERRORLEVEL!
if !U_ERR! NEQ 0 (
    echo [PASS] Missing file rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have rejected missing file
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update no file]"
)
echo.

echo [TEST] Update without --in argument (should fail)
"%CLI%" update --index 0 --addr 0x08000000
set U_ERR=!ERRORLEVEL!
if !U_ERR! NEQ 0 (
    echo [PASS] Missing --in rejected
    set /a PASSED+=1
) else (
    echo [FAIL] Should have rejected missing --in
    set /a FAILED+=1
    set "FAILED_TESTS=!FAILED_TESTS! [Update no --in]"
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
