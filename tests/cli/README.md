# STM32 USB DFU CLI - Test Suite

Complete test automation for the `dfu.exe` command-line tool.

## 🚀 Quick Start

```batch
# 1. Verify setup
verify_setup.bat

# 2. Run smoke test (30 seconds)
smoke_test.bat

# 3. Run full test suite
RUN_TESTS.bat
```

The scripts **automatically locate** `dfu.exe` in the project - no manual configuration needed

## 📖 Documentation

Choose a guide:

| Document | For | Read If... |
|----------|-----|------------|
| **[README_TESTS.md](README_TESTS.md)** | Test details | You want to understand what tests do |
| **[README_FILES.md](README_FILES.md)** | File manifest | You want to know what each file is |

## 🧪 Test Scripts

### Non-Destructive (Safe)
- **smoke_test.bat** - 30-second verification (7 tests)
- **test_cli_main.bat** - Comprehensive testing (50+ tests)
- **test_cli_watch.bat** - Device monitoring (interactive)
- **test_cli_reset.bat** - Exit DFU mode

### Destructive (Modifies Flash Memory Contents)
- **test_cli_destructive.bat** - Combined write/erase/update (30 tests)
- **test_cli_unlock.bat** - Remove read protection (7+ tests)

### Utilities
- **RUN_TESTS.bat** - Menu-driven test runner
- **verify_setup.bat** - Setup verification
- **install_helper.bat** - Installation assistant
- **find_cli.bat** - Path detection (used by all scripts)

## ⚡ Common Tasks

### Verify Everything Works
```batch
verify_setup.bat
```

### Quick Test After Changes
```batch
smoke_test.bat
```

### Full Non-Destructive Testing
```batch
test_cli_main.bat
```

### Test Everything (Including Destructive)
```batch
RUN_TESTS.bat
# Select option 7 (or run test_cli_destructive.bat)
```

## 🔧 Advanced Usage

### Custom CLI Location
```batch
set DFU_CLI_PATH=C:\custom\path\to\dfu.exe
smoke_test.bat
```

### Run from Different Directory
```batch
# Scripts work from anywhere
C:\other\directory> C:\Projects\Stm32.UsbDfu\test\cli\smoke_test.bat
```

### CI/CD Integration
```yaml
# GitHub Actions / Azure DevOps
- run: test/cli/smoke_test.bat
```

## 🎯 Test Results

Scripts provide:
- ✅ Pass/fail status for each test
- 📊 Summary with total passed/failed counts
- 📝 **List of failed test names** (when failures occur)
- 🔍 Detailed output for debugging

Example output:
```
============================================================================
Test Summary
============================================================================
Total Passed: 48
Total Failed: 2

Failed tests: [Info w/backends sttub30] [Info w/backends libusb]
============================================================================
```

## 📦 What's Included

### Core Files (Required)
- `find_cli.bat` - Path detection
- `smoke_test.bat` - Quick verification
- `test_cli_main.bat` - Main test suite
- `RUN_TESTS.bat` - Menu system

### Additional Tests
- `test_cli_destructive.bat` - All memory erasing/writing operations
- `test_cli_reset.bat` - Reset operations
- `test_cli_unlock.bat` - Unlock operations
- `test_cli_watch.bat` - Device monitoring

### Utilities
- `verify_setup.bat` - Setup verification
- `install_helper.bat` - Installation assistant
- `.gitignore` - Git exclusions

### Documentation
- `README.md` - This file (overview)
- `README_TESTS.md` - Test documentation
- `README_FILES.md` - File manifest

## 🏗️ Supported Project Structures

The scripts work with ANY of these structures (and more):

```
✅ Project/src/Stm32.UsbDfu.Cli/bin/.../dfu.exe  (standard)
✅ Project/Stm32.UsbDfu.Cli/bin/.../dfu.exe      (flat)
✅ Project/source/Stm32.UsbDfu.Cli/bin/.../dfu.exe  (alternate)
✅ Anywhere if dfu.exe is in PATH
✅ Anywhere if DFU_CLI_PATH is set
```

## ⚙️ Supported Build Configurations

- ✅ .NET Framework 4.8 (Debug/Release)
- ✅ .NET 8.0 (Debug/Release)
- ✅ Any custom output path (via DFU_CLI_PATH)

## 📊 Test Coverage

| Area | Coverage |
|------|----------|
| **Commands** | All 12 commands (100%) |
| **Options** | 20+ options |
| **Backends** | WinUSB, STTub30, LibUsb |
| **Error Handling** | Missing args, conflicts, invalid inputs |
| **Build Configs** | .NET 4.8 and .NET 8.0 |
| **Platforms** | Windows |

## 🎁 Features

- ✅ **Automatic path detection** - Works in any project structure
- ✅ **Pass/fail tracking** - See exactly what failed
- ✅ **Safe defaults** - Non-destructive tests by default
- ✅ **Flexible execution** - Menu, individual, or automated
- ✅ **Comprehensive coverage** - 100+ total tests

## 🔗 Related

- **Main Project**: [Anp.Stm32.UsbDfu](../../README.md)
- **CLI Documentation**: [Stm32.UsbDfu.Cli](../../src/Stm32.UsbDfu.Cli/README.md)

