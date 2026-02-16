# STM32 USB DFU CLI Test Suite

Comprehensive test scripts for the `Stm32.UsbDfu.Cli` application.

## Overview

This test suite provides comprehensive coverage of all CLI commands and options. Tests are organized into separate scripts based on their destructiveness and requirements.

## Prerequisites

- One STM32 device in DFU mode connected via USB
- Built `dfu.exe` from Stm32.UsbDfu.Cli project
- Windows with batch script support
- Test scripts in `/tests/cli/` directory (recommended)

**Note**: The test scripts automatically locate `dfu.exe`

## Quick Start

### First Time Setup

```batch
REM 1. Copy all test scripts to /tests/cli/ directory in your project

REM 2. Build the CLI project
dotnet build src\Stm32.UsbDfu.Cli

REM 3. Verify everything is set up correctly
cd tests\cli
verify_setup.bat

REM 4. Run quick smoke test (30 seconds)
smoke_test.bat
```

### Recommended Approach (Menu-driven)

```batch
RUN_TESTS.bat
```

This provides a menu-driven interface to run individual test suites or combinations.

### Manual Execution

Run individual test scripts:

```batch
test_cli_main.bat          REM Non-destructive tests (safe)
test_cli_write.bat         REM Write operations (destructive)
test_cli_erase.bat         REM Erase operations (destructive)
test_cli_erase_all.bat     REM Full erase (highly destructive)
test_cli_update.bat        REM Firmware updates (destructive)
test_cli_reset.bat         REM Reset operations (requires manual intervention)
test_cli_unlock.bat        REM Unlock operations (highly destructive)
test_cli_watch.bat         REM Watch/monitoring (interactive)
```

## Test Scripts

### 1. test_cli_main.bat (Non-Destructive)

**Safe to run** - Does not modify device flash.

Tests:
- Version and help information
- Command-specific help for all commands
- Device listing with various options
- Device info retrieval
- Memory region listing
- Memory layout display
- Read operations (various sizes and addresses)
- Backend selection options
- Error handling for invalid inputs

Total Tests: ~50+

### 2. test_cli_destructive.bat (Destructive)

**WARNING: Modifies and erases flash memory**

Combined test suite covering all destructive operations:
- Write operations (256B, 1KB, with verification, error handling)
- Erase operations (4KB, by range, with verification, error handling)
- Erase-all operations (mass erase, block-by-block)
- Update/firmware operations (various configurations, error handling)

**Includes error handling tests:**
- Write/Update with missing files
- Write/Update without required arguments
- Erase without --yes flag
- Erase with conflicting arguments (--addr/--len AND --start/--end)
- Erase without range specification

Total Tests: ~30

Creates test binary files and firmware images in `testoutput/` directory.

### 3. test_cli_reset.bat (May Require Manual Intervention)

**WARNING: Exits DFU mode**

Tests:
- Basic reset (exit DFU mode)
- Reset with explicit jump address
- Different jump addresses
- Backend selection
- Complete workflow (info + read + reset)

**Important**: After each reset, you may need to manually re-enter DFU mode to continue testing. Some STM32 MCUs enter DFU mode automatically if no valid firmware is found.

### 4. test_cli_unlock.bat (Highly Destructive)

**WARNING: Mass erases and removes read protection multiple times**

Tests:
- Basic unlock operation
- Custom timeout configurations
- Backend selection
- Alternative command name (remove-read-protection)
- Error handling

**Important**: 
- Transport errors after reset are EXPECTED and NORMAL
- Device disconnection is part of the unlock process
- Device recovery time is built in between tests
- This test works on unprotected devices as well, reset is the only result

### 5. test_cli_watch.bat (Interactive)

**Safe** - Monitoring only, no modifications

Tests:
- Basic watch with default settings
- Fast polling (250ms)
- Slow polling (5000ms)
- With and without device probing
- VID/PID filtering
- Backend selection
- Continuous monitoring mode

Each test runs for 30 seconds. You can plug/unplug devices during tests to observe arrival/removal events.

### 6. RUN_TESTS.bat (Master Test Runner)

Menu-driven interface providing:
- Individual test suite execution
- Combined non-destructive tests
- Combined all tests (with safety confirmations)
- Safety confirmations for destructive operations

### 7. smoke_test.bat (Quick Verification)

Fast 30-second verification (~7 tests) to confirm CLI is working.

## Test Results

### Output Directory

Tests create a `testoutput/` directory containing:
- Read operation outputs
- Test firmware images
- Write/readback verification files
- Erase verification dumps

### Pass/Fail Tracking

Most test scripts track:
- Total tests passed
- Total tests failed
- Summary at end of execution

## Usage Recommendations

### For Development/CI

```batch
REM Run non-destructive tests only
test_cli_main.bat
```

### For Comprehensive Testing

```batch
REM Use menu system for safety
RUN_TESTS.bat
REM Then select individual tests as needed
```

### For Automated Testing

```batch
REM Run main tests in CI pipeline (non-destructive)
test_cli_main.bat

REM Run destructive tests on dedicated test devices
test_cli_write.bat
test_cli_erase.bat
test_cli_update.bat
```

## Safety Considerations

### Destructive Test Warnings

All destructive test scripts include:
- Clear warnings before execution
- Confirmation prompts
- Descriptions of what will happen
- Pauses for user acknowledgment

### Known Issues/Limitations

1. **Reset Tests**: May Rrquire manual intervention to re-enter DFU mode after each test.

2. **Unlock Tests**: Transport errors after reset are expected behavior, not failures.

3. **Watch Tests**: Interactive nature makes them unsuitable for automated testing.

## Test Coverage

### Commands Tested

✅ list (extensive option testing)  
✅ info (with --index and --path)  
✅ read (multiple sizes and addresses)  
✅ write (with verification)  
✅ erase (range-based)  
✅ erase-all (mass erase and block-by-block)  
✅ update (complete firmware cycle)  
✅ reset (exit DFU mode)  
✅ regions (with --unique)  
✅ layout (with --blocks and --region)  
✅ unlock / remove-read-protection  
✅ watch (monitoring with various options)  

### Options Tested

✅ --index (device selection)  
✅ --path (direct device path)  
✅ --backend (force specific backend)  
✅ --backends (backend mask for discovery)  
✅ --vid / --pid (VID/PID filtering)  
✅ --no-filter / --all (disable filtering)  
✅ --probe / --no-probe (string probing)  
✅ --quiet (reduced output)  
✅ --verify / --no-verify (verification control)  
✅ --mass-erase / --no-mass-erase (erase method)  
✅ --mass-erase-timeout-s / --mass-erase-timeout-ms (custom timeouts)  
✅ --yes (confirmation flag)  
✅ --blocks / --details (layout details)  
✅ --unique (region deduplication)  
✅ --region (specific region selection)  
✅ --interval-ms (watch polling interval)  
✅ --probe-on-arrival (watch device probing)  

### Error Handling Tested

✅ Missing required arguments  
✅ Invalid command names  
✅ Non-existent input files  
✅ Conflicting arguments  
✅ Missing confirmation flags (--yes)  
✅ Invalid device indices  

## File Summary

| File | Purpose | Safety | Tests |
|------|---------|--------|-------|
| `RUN_TESTS.bat` | Master menu system | Safe | N/A |
| `smoke_test.bat` | Quick verification | ✅ Safe | 7 |
| `test_cli_main.bat` | Non-destructive tests | ✅ Safe | 50+ |
| `test_cli_destructive.bat` | Combined write/erase/update | ⚠️ Destructive | 30 |
| `test_cli_reset.bat` | Reset operations | ⚠️ Disruptive | N/A |
| `test_cli_unlock.bat` | Unlock operations | ⚠️⚠️ Highly Destructive | 7+ |
| `test_cli_watch.bat` | Monitoring tests | ✅ Safe | N/A |
