# Anp.Stm32.UsbDfu

STM32 USB DFU/DFUse Library for .NET

A pure managed .NET library for STM32 USB DFU/DFUse operations — device discovery, firmware update, memory read/write/erase, and DFUse memory layout parsing. No external dependencies — all USB communication is handled through direct P/Invoke to OS-native APIs.

## Features

- **Full DFU lifecycle** — device discovery, flash erase (mass and selective), firmware write, read-back verification, exit to application
- **Multiple USB backends** — WinUSB, STTub30 (legacy), and libusb-1.0, with automatic backend resolution from device path or platform
- **Cross-platform** — Windows (.NET Framework 4.8 / .NET 8.0), Linux and macOS (.NET 8.0 via libusb). Also targets .NET Standard 2.0.
- **DFUse memory layout parsing** — supports complex flash topologies including dual-bank, with graceful fallback when descriptors are unavailable
- **Device discovery and monitoring** — built-in enumeration and polling-based device watcher for plug/unplug detection
- **Progress reporting** — determinate and indeterminate progress events suitable for CLI and GUI applications
- **Pure managed code** — no native wrappers, COM references, or NuGet native dependencies to manage

## Installation

Install from [NuGet](https://www.nuget.org/packages/Anp.Stm32.UsbDfu):

```
dotnet add package Anp.Stm32.UsbDfu
```

Or via the Package Manager Console:

```
Install-Package Anp.Stm32.UsbDfu
```

## Quick Start

### Enumerate and Update

```csharp
// Discover connected STM32 DFU devices
var devices = DfuDeviceDiscovery.Enumerate();

if (devices.Count == 0)
    return;

using (var device = devices[0])
{
    device.ProgressChanged += (s, e) => Console.WriteLine(e.Message);
    device.Open();

    byte[] firmware = File.ReadAllBytes("firmware.bin");
    device.UpdateFirmware(firmware, eraseAllFlash: false, verify: true);

    device.ExitDfuMode();
}
```

### Configure Discovery Defaults

Discovery defaults control which devices are found by `DfuDeviceDiscovery.Enumerate()` and by `DfuDeviceWatcher`. Both use the same shared defaults, so configuring once applies everywhere:

```csharp
DfuDeviceDiscovery.ConfigureDefaults(options =>
{
    options.VendorId = 0x0483;            // STMicroelectronics (null to match any VID)
    options.ProductId = 0xDF11;           // DFU mode (null to match any PID)
    options.AllowedBackends = UsbBackends.WinUsb;  // Or WinUsb | StTub30, LibUsb, Auto
    options.ProbeDeviceInfo = true;       // Briefly open each device to read product name
                                          // and serial number during enumeration
});
```

`ConfigureDefaults` is thread-safe — changes take effect on subsequent discovery calls without affecting any enumeration already in progress. When `ProbeDeviceInfo` is `true`, the watcher will also probe newly arrived devices so that `DisplayName` and `SerialNumber` are populated immediately in the `DeviceArrived` event.

### Watch for Devices

```csharp
using (var watcher = new DfuDeviceWatcher(pollInterval: TimeSpan.FromSeconds(2)))
{
    watcher.DeviceArrived += (s, e) =>
    {
        Console.WriteLine($"Connected: {e.Device.DisplayName}");
    };

    watcher.DeviceRemoved += (s, e) =>
    {
        Console.WriteLine($"Removed: {e.DevicePath}");
    };

    watcher.Start();

    // ...

    watcher.Stop();
}
```

### Create a Device from a Known Path

If you already have a device path from external discovery (e.g. using [PnpDeviceToolkit](https://github.com/andrewpono/PnpDeviceToolkit) or another PnP monitoring solution), you can create a `DfuDevice` directly:

```csharp
// Device path obtained from external PnP discovery / monitoring
string devicePath = @"\\?\usb#vid_0483&pid_df11#...#{dee824ef-729b-4a0e-9c14-b7117d33a817}";

using (var device = new DfuDevice(devicePath, UsbBackends.Auto, probeDeviceInfo: true))
{
    device.Open();

    // Read 1024 bytes from flash start
    byte[] data = device.ReadMemory(0x08000000, 1024);
}
```

This is useful when integrating with applications that already have their own device enumeration, want finer control over PnP notifications (RegisterDeviceNotification / WMI / DeviceInformationStatics), or need to monitor non-DFU interfaces alongside DFU devices.

## Memory Operations

Read and write operations work with any memory region accessible through DFU — flash, RAM, option bytes, OTP, etc. Erase operations apply to flash only.

### Read

```csharp
device.Open();

// Read from flash
byte[] firmware = device.ReadMemory(startAddress: 0x08000000, numBytes: 4096);

// Read option bytes
byte[] optionBytes = device.ReadMemory(startAddress: 0x1FFF7800, numBytes: 16);
```

### Erase

```csharp
// Mass erase (entire flash)
device.EraseAllFlash();

// Selective erase (block-aligned range)
device.EraseFlashBlocks(startAddress: 0x08000000, endAddress: 0x0800FFFF);
```

### Write

```csharp
byte[] data = File.ReadAllBytes("data.bin");

// Flash must be erased before writing
device.EraseFlashBlocks(0x08000000, 0x08000000 + (uint)data.Length - 1);
device.WriteMemory(data, startAddress: 0x08000000);
```

### Firmware Update

```csharp
byte[] firmware = File.ReadAllBytes("firmware.bin");

// Erase, write, and verify in one call
device.UpdateFirmware(firmware, eraseAllFlash: false, verify: true);
```

### Remove Read Protection

```csharp
// WARNING: This erases all flash and resets the device.
// A transport exception is expected after this operation.
try
{
    device.RemoveReadProtection();
}
catch (DfuTransportException)
{
    // Expected — device has reset
}
```

## DFUse Memory Map

STM32 devices in DFU mode expose their memory layout via USB string descriptors. The library parses these automatically and makes them available for inspection:

```csharp
device.Open();

// List all memory regions reported by the device
IReadOnlyList<string> regions = device.GetMemoryRegionNames();
// e.g. ["Internal Flash", "Option Bytes"]

// Get the parsed layout for a specific region
MemoryLayout flash = device.GetMemoryRegionLayout("Internal Flash");
Console.WriteLine($"Flash: {flash.StartAddress:X8}..{flash.EndAddress:X8}, {flash.Blocks.Count} blocks");

// Or get everything at once
IReadOnlyList<MemoryLayout> allRegions = device.GetMemoryRegions();
```

## Configuration

### Mass Erase Timeout

Mass erase duration varies by device. The default timeout is 40 seconds. Adjust if needed:

```csharp
device.MassEraseTimeout = TimeSpan.FromSeconds(60);
```

### Erase Strategy

By default, full-flash erase uses the DFUse mass erase command. To force block-by-block erase:

```csharp
device.PreferMassEraseForFullErase = false;
```

Note: if the device's DFUse memory layout cannot be parsed (fallback layout), mass erase is used regardless of this setting because block boundaries are unknown.

## USB Backends

| Backend | Platform | Driver | Notes |
|---------|----------|--------|-------|
| **WinUSB** | Windows | WinUSB (inbox) | Recommended. Install with [Zadig](https://zadig.akeo.ie/) or a custom INF. |
| **STTub30** | Windows | STTub30 | Legacy. Deprecated by ST, incompatible with Memory Integrity. |
| **LibUsb** | Linux, macOS, Windows | libusb-1.0 | Requires `libusb-1.0` installed. On Windows, requires `libusb-1.0.dll` on PATH or next to the library, uses WinUSB. |

Backend selection is automatic — the library infers the backend from the device path and platform. To override:

```csharp
var device = new DfuDevice(path, backend: UsbBackends.WinUsb);
```

## Target Frameworks

- .NET Framework 4.8
- .NET Standard 2.0
- .NET 8.0

The library uses C# 7.3 language features for broad toolchain compatibility.

## Exception Hierarchy

All library-specific exceptions derive from `DfuException`:

| Exception | Meaning |
|-----------|---------|
| `DfuException` | Base class for all DFU errors |
| `DfuTransportException` | USB transport failure (includes backend, device path, native error code) |
| `DfuDeviceNotOpenException` | Operation attempted on a closed device |
| `DfuVerificationException` | Read-back verification mismatch (includes offset and address) |
| `InvalidDfuStateException` | Device reported an unexpected DFU state |

## Limitations

- **No read-modify-write.** Flash write operations require the target range to be erased first. The library does not perform read-modify-write internally — erase granularity is always at the block level as defined by the DFUse memory layout. If you need to update a portion of a block without losing adjacent data, read the full block first, merge your changes, erase, and write back. The parsed `MemoryLayout` and its `Blocks` collection provide the block boundaries needed to implement this.

- **Single-consumer.** `DfuDevice` does not support concurrent operations. Callers must serialize access if sharing a device instance across threads.

- **Polling-based watcher.** `DfuDeviceWatcher` uses periodic enumeration rather than OS-level PnP notifications. For lower-latency or more granular plug/unplug detection, use an external PnP monitoring solution (e.g. [PnpDeviceToolkit](https://github.com/andrewpono/PnpDeviceToolkit)) and construct `DfuDevice` instances directly from discovered paths.

## References

- [USB DFU 1.1 Specification](https://www.usb.org/sites/default/files/DFU_1.1.pdf) — USB-IF Device Firmware Upgrade specification
- [AN3156](https://www.st.com/resource/en/application_note/an3156-usb-dfu-protocol-used-in-the-stm32-bootloader-stmicroelectronics.pdf) — STMicroelectronics DFUse protocol application note
- [WinUSB API](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/using-winusb-api-to-communicate-with-a-usb-device) — Microsoft WinUSB documentation
- [libusb](https://libusb.info/) — Cross-platform USB access library

## License

MIT — see `LICENSE`.