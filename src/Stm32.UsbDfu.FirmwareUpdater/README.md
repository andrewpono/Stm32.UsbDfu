# STM32 USB DFU Firmware Updater

A Windows desktop application for STM32 USB DFU/DFUse operations — firmware update, memory read/write/erase, device discovery, and memory layout inspection.

Serves as both a demo for the [Anp.Stm32.UsbDfu](https://www.nuget.org/packages/Anp.Stm32.UsbDfu) library and a fully functional portable firmware updater suitable for production use.

## Features

- **Device discovery** with optional automatic refresh and hot-plug watcher
- **Firmware update** with configurable erase, verify, and reset options
- **Drag-and-drop** firmware file loading
- **Memory read** — read arbitrary memory ranges and save to file (advanced mode)
- **Memory map** — query and display DFUse memory layout reported by the device
- **Mass erase** and **block-by-block erase** with configurable strategy
- **Remove read protection** (mass erases all memory)
- **Multiple USB backends** — WinUSB (recommended), STTub30 (legacy), LibUSB, or automatic selection
- **Device watcher** — polling-based detection of device connection/disconnection
- **Event log** — timestamped log with copy and save-to-file support
- **Settings persistence** — firmware path, options, and UI state saved across sessions

## Prerequisites

- Windows with .NET Framework 4.8
- WinUSB driver installed for your STM32 DFU device (recommended) — use [Zadig](https://zadig.akeo.ie/) if needed
- Alternatively, use legacy STTub30 driver from STMicroelectronics

## Quick Start

1. Connect your STM32 board in DFU mode
2. Select the device from the dropdown (or click the refresh button)
3. Choose a firmware `.bin` file (browse or drag-and-drop)
4. Check desired options (Erase All Flash, Verify, Reset)
5. Click **Update**

## User Interface

### Basic Mode

![Basic Mode](../../docs/images/ui_basic_mode.png)

The default view provides a streamlined interface:

- **Device** — dropdown with connected DFU devices and a refresh button. Right-click for device properties.
- **Firmware File** — path input with browse button and drag-and-drop support
- **Write** — update options (Erase All Flash, Verify, Reset) and the Update button
- **Status** — displays the current operation stage
- **Progress bar** — shows operation progress with text overlay

### Advanced Mode

![Advanced Mode](../../docs/images/ui_advanced_mode.png)

Enable via **Options > Advanced Mode** to reveal additional controls:

- **Start Address Override** — specify a custom write start address instead of using the device's reported flash start
- **Read Memory** — read a memory range by address and size, save as `.bin` file (enable via **Options > Enable Read Memory**)
- **Event Log** — detailed timestamped log of all operations. Supports multi-select, copy (Ctrl+C), clear (Del), and save to file.

### Menu

| Menu | Item | Description |
|------|------|-------------|
| File | Open FW File | Browse for a firmware file |
| File | Open Settings Location | Open the folder containing the settings XML file |
| File | Save Log | Save the event log to a text file |
| Tools | Erase | Mass erase device flash |
| Tools | Reset | Exit DFU mode / reset device |
| Tools | Remove Read Protection | Remove RDP (erases all memory) |
| Tools | Get Memory Map | Display the device's DFUse memory layout |
| Options | Advanced Mode | Toggle advanced interface |
| Options | Enable Read Memory | Show/hide the Read Memory panel |
| Options | Enable Watcher | Toggle automatic device polling |
| Options | Enable Mass Erase | Use single-operation mass erase vs. block-by-block |
| Options | USB Drivers | Select which USB backends to use for discovery |
| Options | Max Log Entries | Configure event log history limit |

## Settings

Application settings are persisted to an XML file in the user's application data folder. Saved state includes:

- Firmware file path
- Advanced mode, read panel, and watcher toggle states
- Erase, verify, and reset preferences
- Start address override and hex values
- Read address and size
- USB backend selection
- Max log entries

## Limitations

### Binary Files Only

This tool works exclusively with raw binary (`.bin`) files. It does not support the `.hex` or `.dfu` file format specified in the DFU specification. When programming firmware, you must provide raw binary files extracted from the toolchain or converted from other formats.

### No Read-Modify-Write Support

The application does not implement read-modify-write operations. You cannot read existing firmware, modify specific bytes, and write it back in a single operation. If you need to preserve certain memory regions while updating others:

1. Read the entire region to a file (via advanced mode)
2. Modify the file externally
3. Write the modified file back to the device


### Windows Only

The WPF application targets .NET Framework 4.8 and runs on Windows only. For cross-platform usage, use the [CLI tool](../Stm32.UsbDfu.Cli/README.md).

### Polling-Based Device Watcher

Device detection uses periodic enumeration rather than OS-level PnP notifications.

## Technical Details

- **Framework**: WPF, .NET Framework 4.8
- **Architecture**: MVVM with service injection
- **DFU Specification**: USB DFU 1.1
- **DFUse Protocol**: STMicroelectronics AN3156
- **Default VID/PID**: 0x0483 / 0xDF11 (STMicroelectronics DFU)
- **Dependencies**: [Refractored.MvvmHelpers](https://github.com/jamesmontemagno/mvvm-helpers) v1.6.2

## License

MIT — see `LICENSE`.
