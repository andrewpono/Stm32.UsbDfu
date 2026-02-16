// ExternalDiscovery — Create a DfuDevice from a known device path.
//
// Demonstrates constructing DfuDevice directly when the device path comes
// from an external source such as PnpDeviceToolkit, RegisterDeviceNotification,
// WMI, or any other PnP monitoring solution.
//
// Usage: ExternalDiscovery <device-path> [firmware.bin]
//
// Examples:
//   ExternalDiscovery "\\?\usb#vid_0483&pid_df11#..."
//   ExternalDiscovery "\\?\usb#vid_0483&pid_df11#..." firmware.bin
//   ExternalDiscovery "libusb:001:004"

using Anp.Stm32.UsbDfu;
using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Events;
using Anp.Stm32.UsbDfu.Exceptions;
using System;
using System.IO;

namespace Samples.ExternalDiscovery
{
    class Program
    {
        static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.WriteLine("Usage: ExternalDiscovery <device-path> [firmware.bin]");
                Console.WriteLine();
                Console.WriteLine("Creates a DfuDevice from a device path obtained externally.");
                Console.WriteLine("If a firmware file is provided, performs erase + write + verify.");
                Console.WriteLine();
                Console.WriteLine("To find device paths, use DfuDeviceDiscovery.Enumerate() or an");
                Console.WriteLine("external tool such as PnpDeviceToolkit:");
                Console.WriteLine("  https://github.com/andrewpono/PnpDeviceToolkit");
                return 1;
            }

            string devicePath = args[0];
            string firmwarePath = args.Length > 1 ? args[1] : null;

            // Create the device directly from a known path.
            //
            // UsbBackends.Auto infers the backend from the path:
            //   - Windows paths with WinUSB GUID → WinUsb
            //   - Windows paths with STTub30 GUID → StTub30
            //   - Paths starting with "libusb:" → LibUsb
            //
            // Set probeDeviceInfo: true to read product name and serial number
            // immediately (briefly opens and closes the device).

            using (var device = new DfuDevice(devicePath, UsbBackends.Auto, probeDeviceInfo: true))
            {
                Console.WriteLine($"Device: {device.DisplayName}");
                Console.WriteLine($"Backend: {device.BackendUsed}");

                if (device.VendorId.HasValue)
                    Console.WriteLine($"VID: 0x{device.VendorId:X4}");
                if (device.ProductId.HasValue)
                    Console.WriteLine($"PID: 0x{device.ProductId:X4}");

                Console.WriteLine();

                device.ProgressChanged += OnProgress;
                device.Open();

                // Show memory map
                var regions = device.GetMemoryRegionNames();
                Console.WriteLine($"Memory regions: {string.Join(", ", regions)}");
                Console.WriteLine();

                if (firmwarePath != null)
                {
                    if (!File.Exists(firmwarePath))
                    {
                        Console.Error.WriteLine($"File not found: {firmwarePath}");
                        return 1;
                    }

                    byte[] firmware = File.ReadAllBytes(firmwarePath);
                    Console.WriteLine($"Updating firmware: {firmwarePath} ({firmware.Length} bytes)");

                    device.UpdateFirmware(firmware, eraseAllFlash: false, verify: true);

                    Console.WriteLine();
                    Console.WriteLine("Update successful.");

                    try
                    {
                        device.ExitDfuMode();
                        Console.WriteLine("Device reset to application mode.");
                    }
                    catch (DfuTransportException)
                    {
                        Console.WriteLine("Device has reset (expected).");
                    }
                }
                else
                {
                    // No firmware file — just read and display first 256 bytes of flash
                    var flashLayout = device.GetMemoryRegionLayout("Internal Flash");
                    uint start = flashLayout.StartAddress;
                    int readLen = Math.Min(256, (int)flashLayout.Size);

                    Console.WriteLine($"Reading {readLen} bytes from 0x{start:X8}...");
                    byte[] data = device.ReadMemory(start, readLen);

                    Console.WriteLine($"First 16 bytes: {BitConverter.ToString(data, 0, Math.Min(16, data.Length))}");
                }
            }

            return 0;
        }

        private static void OnProgress(object sender, DfuProgressEventArgs e)
        {
            if (e.IsIndeterminate)
            {
                Console.WriteLine($"  [{e.Stage}] {e.Message}");
            }
            else
            {
                Console.Write($"\r  [{e.Stage}] {e.Percentage,3}% — {e.Message}");
                if (e.Value == e.Maximum)
                    Console.WriteLine();
            }
        }
    }
}
