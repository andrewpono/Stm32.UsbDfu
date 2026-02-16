# STM32 USB DFU CLI

A cross-platform command-line tool for STM32 USB DFU/DFUse operations — firmware update, memory read/write/erase, device discovery, memory layout inspection, and device monitoring on Windows, Linux, and macOS.

## Features

- **Multi-platform support**: Runs on Windows, Linux, and macOS with unified command syntax
- **Multiple USB backends**: WinUSB and STTub30 (Windows), LibUsb (Linux/macOS)
- **Comprehensive DFU operations**: Read, write, erase, verify, and update firmware
- **DFUse protocol support**: Handles complex STM32 memory layouts including dual-bank configurations
- **Flexible device selection**: By index, path, serial number, or product name matching
- **JSON output**: Machine-readable output for automation and integration
- **Device monitoring**: Watch for device arrival/removal events in real-time

## Installation

### Prerequisites

#### Windows
- .NET Framework 4.8 or .NET 8.0 Runtime
- WinUSB driver (recommended) or STTub30 legacy driver
- Use [Zadig](https://zadig.akeo.ie/) to install the WinUSB driver if needed

#### Linux
- .NET 8.0 Runtime
- libusb-1.0 (install via package manager: `sudo apt-get install libusb-1.0-0`)

#### macOS
- .NET 8.0 Runtime (install via: `brew install dotnet`)
- libusb (install via: `brew install libusb`)

### Download

Download the latest release from the releases page or build from source.

## Quick Start

List all connected DFU devices:
```bash
dfu list
```

Show device information:
```bash
dfu info --index 0
```

Update firmware (erase, program, and verify):
```bash
dfu update --index 0 --in firmware.bin --erase-all
```

## Commands

### Device Discovery

#### `list`
List all DFU-capable devices connected to the system.

```bash
dfu list
dfu list --json
dfu list --vid 0x0483 --pid 0xdf11
dfu list --no-probe  # Skip reading product/serial strings
```

**Options:**
- `--json`: Output devices in JSON format
- `--probe true|false`: Enable/disable probing device strings (default: true)
- `--backends <mask>`: Filter by backend (auto|all|winusb|sttub30|libusb)

#### `watch`
Monitor device arrival and removal events in real-time.

```bash
dfu watch
dfu watch --interval-ms 500 --probe-on-arrival
dfu watch --vid 0x0483 --pid 0xdf11
```

**Options:**
- `--interval-ms N`: Poll interval in milliseconds (default: 1000)
- `--probe-on-arrival`: Probe device info when devices arrive (default: true)
- `--vid 0xXXXX`: Filter by vendor ID
- `--pid 0xXXXX`: Filter by product ID
- `--no-filter`: Disable VID/PID filtering
- `--backends <mask>`: Backend mask for discovery

### Device Information

#### `info`
Display detailed device information including DFU version, transfer size, and capabilities.

```bash
dfu info --index 0
dfu info --serial 123456789ABC
dfu info --only  # Require exactly one device
```

#### `regions`
List DFUse memory region names from the device's memory layout descriptor.

```bash
dfu regions --index 0
dfu regions --only --unique
dfu regions --index 0 --json
```

**Options:**
- `--unique`: Deduplicate region names (case-insensitive)
- `--json`: Output in JSON format

#### `layout`
Show detailed DFUse memory layout with address ranges, sector sizes, and permissions.

```bash
dfu layout --index 0
dfu layout --index 0 --blocks
dfu layout --index 0 --region "Internal Flash" --blocks
dfu layout --index 0 --json
```

**Options:**
- `--region <name>`: Show only the specified region
- `--all-layouts`: Show all layouts (default if no region specified)
- `--blocks`: Include per-block ranges and permissions
- `--details`: Alias for --blocks
- `--json`: Output in JSON format

### Memory Operations

#### `read`
Read memory from the device and save to a file.

```bash
dfu read --index 0 --addr 0x08000000 --len 1024 --out dump.bin
dfu read --only --addr 0x08000000 --len 0x10000 --out firmware_backup.bin
```

**Options:**
- `--addr 0xXXXXXXXX`: Start address (required)
- `--len N`: Number of bytes to read (required)
- `--out <file>`: Output file path (required)

#### `write`
Write data from a file to device memory.

```bash
dfu write --index 0 --addr 0x08000000 --in firmware.bin
dfu write --only --addr 0x08004000 --in data.bin
```

**Options:**
- `--addr 0xXXXXXXXX`: Start address (required)
- `--in <file>`: Input file path (required)

#### `erase`
Erase a specific memory range.

```bash
# Using start and end addresses
dfu erase --index 0 --start 0x08000000 --end 0x08007FFF --yes

# Using start address and length
dfu erase --index 0 --addr 0x08000000 --len 0x8000 --yes
```

**Options:**
- `--start 0xXXXXXXXX`: Start address
- `--end 0xXXXXXXXX`: End address (inclusive)
- `--addr 0xXXXXXXXX`: Alternative start address
- `--len N`: Length in bytes (when using --addr)
- `--yes`: Required confirmation flag

#### `erase-all`
Erase all memory or use mass erase if supported.

```bash
dfu erase-all --index 0 --yes
dfu erase-all --only --yes --no-mass-erase  # Force block-by-block erase
dfu erase-all --index 0 --yes --mass-erase-timeout-s 60
```

**Options:**
- `--yes`: Required confirmation flag
- `--no-mass-erase`: Force block-by-block erase instead of mass erase
- `--mass-erase-timeout-s N`: Mass erase timeout in seconds
- `--mass-erase-timeout-ms N`: Mass erase timeout in milliseconds

#### `update`
Complete firmware update workflow: erase, program, and verify.

```bash
dfu update --index 0 --in firmware.bin --erase-all
dfu update --only --in firmware.bin --addr 0x08004000
dfu update --index 0 --in firmware.bin --erase-all --no-verify --no-reset
```

**Options:**
- `--in <file>`: Input firmware file (required)
- `--addr 0xXXXXXXXX`: Start address (default: 0x08000000)
- `--erase-all`: Erase all memory before programming
- `--no-verify`: Skip verification after programming
- `--no-reset`: Don't reset device after update
- `--mass-erase-timeout-s N`: Mass erase timeout override

### Device Control

#### `reset`
Exit DFU mode and jump to application code.

```bash
dfu reset --index 0
dfu reset --only --addr 0x08000000  # Jump to specific address
```

**Options:**
- `--addr 0xXXXXXXXX`: Jump to this address (optional)

#### `unlock`
Remove read-out protection (performs mass erase and resets the device).

```bash
dfu unlock --index 0 --yes
dfu unlock --only --yes --mass-erase-timeout-s 60
```

**Options:**
- `--yes`: Required confirmation flag
- `--mass-erase-timeout-s N`: Mass erase timeout override
- `--mass-erase-timeout-ms N`: Mass erase timeout override

## Device Selection

All device-specific commands support multiple selection methods:

### By Index
Select device by zero-based index from `dfu list` output:
```bash
dfu info --index 0
```

### By Path
Select device by platform-specific device path:
```bash
dfu info --path "\\?\usb#vid_0483&pid_df11#..."
```

### By Serial Number
Select device by exact serial number match:
```bash
dfu info --serial 123456789ABC
```

### By Name Matching
Select device by partial product name match (requires --probe):
```bash
dfu info --name-contains "STM32" --probe
```

### Selection Constraints
- `--only`: Require exactly one matching device (command fails if zero or multiple matches)
- `--first`: Use the first matching device (same as --index 0)

## Global Options

### USB Filtering
```bash
--vid 0x0483          # Vendor ID (default: STMicroelectronics)
--pid 0xdf11          # Product ID (default: DFU)
--no-filter           # Enumerate all DFU-capable devices
--all                 # Alias for --no-filter
```

### Backend Selection
```bash
--backends <mask>     # Discovery backends: auto|all|winusb|sttub30|libusb
--backend <name>      # Force backend for --path: auto|winusb|sttub30|libusb
```

Backend priority on Windows: WinUSB → STTub30 → LibUsb  
Backend on Linux/macOS: LibUsb only

### Output Control
```bash
--json                # JSON output for list/info/regions/layout commands
--quiet               # Reduce progress output
--version             # Show version information
--probe true|false    # Enable/disable device string probing (default: true)
--no-probe            # Disable probing (faster discovery)
```

## Examples

### Basic Workflow

1. **Discover devices:**
   ```bash
   dfu list
   ```

2. **Check device info:**
   ```bash
   dfu info --index 0
   ```

3. **View memory layout:**
   ```bash
   dfu layout --index 0 --blocks
   ```

4. **Update firmware:**
   ```bash
   dfu update --index 0 --in firmware.bin --erase-all
   ```

### Automation with JSON

```bash
# List devices in JSON format
dfu list --json > devices.json

# Get detailed layout
dfu layout --index 0 --json > memory_layout.json

# Parse and process with jq
dfu list --json | jq '.devices[0].serial'
```

### Advanced Usage

```bash
# Backup current firmware
dfu read --index 0 --addr 0x08000000 --len 0x20000 --out backup.bin

# Partial update without full erase
dfu write --index 0 --addr 0x08004000 --in bootloader.bin

# Manual erase and program
dfu erase --index 0 --start 0x08000000 --end 0x0801FFFF --yes
dfu write --index 0 --addr 0x08000000 --in firmware.bin

# Monitor device connection
dfu watch --interval-ms 500 --vid 0x0483 --pid 0xdf11
```

### Working with Multiple Devices

```bash
# Require exactly one device
dfu update --only --in firmware.bin --erase-all

# Update specific device by serial
dfu update --serial 123456789ABC --in firmware.bin --erase-all

# Update device matching name
dfu update --name-contains "STM32F4" --probe --in firmware.bin --erase-all
```

## Limitations

### Binary Files Only
This tool works exclusively with raw binary (`.bin`) files. It does not support the `.dfu` file format specified in the DFU specification. When programming firmware, you must provide raw binary files extracted from your toolchain or converted from other formats.

### No Read-Modify-Write Support
The CLI does not implement read-modify-write operations. You cannot read existing firmware, modify specific bytes, and write it back in a single operation. If you need to preserve certain memory regions while updating others:

1. Read the entire region to a file
2. Modify the file externally
3. Write the modified file back to the device

Alternatively, use targeted erase and write operations at specific addresses to update only the necessary portions of memory.

## Platform-Specific Notes

### Windows

- **WinUSB** (recommended): Best performance and compatibility. Install via Zadig if needed.
- **STTub30**: Legacy driver from STMicroelectronics.
- Device paths use Windows USB format: `\\?\usb#vid_0483&pid_df11#...`

### Linux

- **LibUsb**: Native Linux support via libusb-1.0
- Requires appropriate udev rules for non-root access:
  ```
  # /etc/udev/rules.d/50-stm32-dfu.rules
  SUBSYSTEMS=="usb", ATTRS{idVendor}=="0483", ATTRS{idProduct}=="df11", MODE="0666"
  ```
- Device paths use Linux USB format: `/dev/bus/usb/001/002`

### macOS

- **LibUsb**: Native macOS support via libusb (Homebrew installation)
- Requires .NET 8.0 Runtime (install via: `brew install dotnet`)
- No special permissions typically required for USB device access
- Device paths use libusb format

## Technical Details

- **DFU Specification**: USB DFU 1.1
- **DFUse Protocol**: STMicroelectronics AN3156
- **Supported Devices**: STM32 microcontrollers with USB DFU bootloader
- **Default VID/PID**: 0x0483/0xDF11 (STMicroelectronics DFU)
- **File Format**: Raw binary files only (`.bin`); `.dfu` or `.hex` formats not supported

## License

MIT — see `LICENSE`.
