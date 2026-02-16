# Test Scripts File Manifest

Complete list of all test files for STM32 USB DFU CLI.

## Required Files

These files must be present for tests to work:

| File | Purpose | Required |
|------|---------|----------|
| `find_cli.bat` | Locates dfu.exe in project structure | ✅ Yes |
| `verify_setup.bat` | Verifies test environment setup | ⭐ Recommended |
| `.gitignore` | Excludes test output from git | ⭐ Recommended |

## Test Scripts

### Main Test Scripts

| File | Type | Tests | Description |
|------|------|-------|-------------|
| `smoke_test.bat` | Non-destructive | 7 | Quick 30-second verification |
| `test_cli_main.bat` | Non-destructive | 50+ | Comprehensive non-destructive tests with pass/fail tracking |
| `test_cli_destructive.bat` | Destructive | 30 | Combined write/erase/update tests with tracking |
| `test_cli_reset.bat` | Disruptive | N/A | Reset operations (exits DFU mode) |
| `test_cli_unlock.bat` | Highly Destructive | 7+ | Unlock operations with tracking |
| `test_cli_watch.bat` | Non-destructive | N/A | Interactive device monitoring |

### Menu and Documentation

| File | Purpose |
|------|---------|
| `RUN_TESTS.bat` | Menu-driven test runner |
| `README_TESTS.md` | Detailed test documentation |
| `README_FILES.md` | This file |

## Runtime Files/Directories

Created automatically during test execution:

| Path | Created By | Purpose |
|------|------------|---------|
| `testoutput/` | All test scripts | Test artifacts and output files |
| `testoutput/*.bin` | Read/write tests | Binary data for verification |
| `testoutput/firmware_*.bin` | Update tests | Test firmware images |
| `testoutput/readback_*.bin` | Verification tests | Read-back data for comparison |

## Installation

### Minimal Installation (Menu System Only)

If you only want the menu system:

```
tests/cli/
├── find_cli.bat          ← Required
├── RUN_TESTS.bat         ← Menu
├── smoke_test.bat        ← Quick test
└── test_cli_main.bat     ← Main tests
```

### Recommended Installation (All Features)

For full functionality:

```
tests/cli/
├── find_cli.bat          ← Required helper
├── verify_setup.bat      ← Setup verification
├── .gitignore            ← Git exclusions
├── RUN_TESTS.bat         ← Menu system
├── smoke_test.bat        ← Quick verification
├── test_cli_main.bat     ← Non-destructive tests
├── test_cli_destructive.bat  ← Destructive tests
├── test_cli_reset.bat    ← Reset tests
├── test_cli_unlock.bat   ← Unlock tests
├── test_cli_watch.bat    ← Monitoring tests
├── README_TESTS.md       ← Test documentation
├── README_SETUP.md       ← Setup guide
└── README_FILES.md       ← This file
```

## File Dependencies

### Dependency Graph

```
RUN_TESTS.bat
├── requires: find_cli.bat (for verification only)
└── calls: All test_*.bat scripts

smoke_test.bat
└── requires: find_cli.bat

test_cli_main.bat
└── requires: find_cli.bat

test_cli_destructive.bat
└── requires: find_cli.bat

test_cli_reset.bat
└── requires: find_cli.bat

test_cli_unlock.bat
└── requires: find_cli.bat

test_cli_watch.bat
└── requires: find_cli.bat

verify_setup.bat
└── requires: find_cli.bat
```

**Key Insight**: Every test script depends on `find_cli.bat`. If you're missing any test scripts, the menu system will still work for the scripts that are present.
