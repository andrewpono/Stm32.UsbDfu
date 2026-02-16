# Stm32.UsbDfu

.NET library, CLI tool, and WPF app for STM32 USB DFU/DFUse operations — device discovery, firmware update, memory read/write/erase, and DFUse memory layout parsing.

![Basic Mode](docs/images/ui_basic_mode.png)

## Projects

| Project | Description | Platforms |
|---------|-------------|-----------|
| [Anp.Stm32.UsbDfu](src/Stm32.UsbDfu/README.md) | Core library — device discovery, erase, read, write, verify, DFUse memory layout parsing. Pure managed code, no native dependencies. | Windows, Linux, macOS |
| [STM32 USB DFU CLI](src/Stm32.UsbDfu.Cli/README.md) | Command-line tool (`dfu`) for firmware update, memory read/write/erase, device discovery, and device info with JSON output. | Windows, Linux, macOS |
| [STM32 USB DFU Firmware Updater](src/Stm32.UsbDfu.FirmwareUpdater/README.md) | WPF desktop application — drag-and-drop firmware updates with advanced memory operations. | Windows |

## Quick Start

### Library

Install from [NuGet](https://www.nuget.org/packages/Anp.Stm32.UsbDfu):

```
dotnet add package Anp.Stm32.UsbDfu
```

```csharp
var devices = DfuDeviceDiscovery.Enumerate();

using (var device = devices[0])
{
    device.ProgressChanged += (s, e) => Console.WriteLine(e.Message);
    device.Open();

    byte[] firmware = File.ReadAllBytes("firmware.bin");
    device.UpdateFirmware(firmware, eraseAllFlash: false, verify: true);

    device.ExitDfuMode();
}
```

See the [library README](src/Stm32.UsbDfu/README.md) for full API documentation.

### CLI

```bash
dfu list
dfu update --index 0 --in firmware.bin --erase-all
```

See the [CLI README](src/Stm32.UsbDfu.Cli/README.md) for all commands and options.

### Desktop App

1. Connect your STM32 board in DFU mode
2. Select device, choose a `.bin` file, click **Update**

See the [Firmware Updater README](src/Stm32.UsbDfu.FirmwareUpdater/README.md) for the full UI guide.

## USB Backends

| Backend | Platform | Notes |
|---------|----------|-------|
| **WinUSB** | Windows | Recommended. Install with [Zadig](https://zadig.akeo.ie/) if needed. |
| **STTub30** | Windows | Legacy ST driver, deprecated. |
| **LibUsb** | Linux, macOS, Windows | Requires [libusb-1.0](https://libusb.info/) installed. |

## Target Frameworks

| Project | net48 | netstandard2.0 | net8.0 |
|---------|:-----:|:--------------:|:------:|
| Library | x | x | x |
| CLI | x | | x |
| Firmware Updater | x | | |

## References

- [USB DFU 1.1 Specification](https://www.usb.org/sites/default/files/DFU_1.1.pdf) — USB-IF Device Firmware Upgrade specification
- [AN3156](https://www.st.com/resource/en/application_note/an3156-usb-dfu-protocol-used-in-the-stm32-bootloader-stmicroelectronics.pdf) — STMicroelectronics DFUse protocol application note
- [API Reference](docs/Stm32.UsbDfu-API.md) — Library API documentation

## License

MIT — see [LICENSE](LICENSE).
