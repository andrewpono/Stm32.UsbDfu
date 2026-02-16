// BasicUpdate — Discover a device, update firmware, and exit DFU mode.
//
// Usage: BasicUpdate <firmware.bin> [--erase-all] [--no-verify] [--address 0x08000000]

using Anp.Stm32.UsbDfu;
using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Events;
using Anp.Stm32.UsbDfu.Exceptions;
using System;
using System.IO;

namespace Samples.BasicUpdate
{
    class Program
    {
        static int Main(string[] args)
        {
            if (args.Length == 0 || args[0] == "--help")
            {
                Console.WriteLine("Usage: BasicUpdate <firmware.bin> [--erase-all] [--no-verify] [--address 0x08000000]");
                return 1;
            }

            string filePath = args[0];
            bool eraseAll = Array.Exists(args, a => a == "--erase-all");
            bool verify = !Array.Exists(args, a => a == "--no-verify");
            uint? address = ParseAddressArg(args);

            if (!File.Exists(filePath))
            {
                Console.Error.WriteLine($"File not found: {filePath}");
                return 1;
            }

            byte[] firmware = File.ReadAllBytes(filePath);
            Console.WriteLine($"Firmware: {filePath} ({firmware.Length} bytes)");

            // Discover devices using default VID/PID (0x0483 / 0xDF11)
            var devices = DfuDeviceDiscovery.Enumerate();

            if (devices.Count == 0)
            {
                Console.Error.WriteLine("No STM32 DFU devices found.");
                return 1;
            }

            if (devices.Count > 1)
            {
                Console.WriteLine($"Found {devices.Count} devices, using the first one.");
            }

            using (var device = devices[0])
            {
                device.ProgressChanged += OnProgress;

                Console.WriteLine($"Device: {device.DisplayName}");
                Console.WriteLine($"Backend: {device.BackendUsed}");

                device.Open();

                Console.WriteLine($"VID: 0x{device.VendorId:X4}, PID: 0x{device.ProductId:X4}");
                Console.WriteLine($"Serial: {device.SerialNumber}");
                Console.WriteLine();

                try
                {
                    device.UpdateFirmware(firmware, eraseAll, verify, address);
                    Console.WriteLine();
                    Console.WriteLine("Firmware update successful.");
                }
                catch (DfuVerificationException ex)
                {
                    Console.Error.WriteLine();
                    Console.Error.WriteLine($"Verification failed: {ex.Message}");
                    if (ex.MismatchAddress.HasValue)
                        Console.Error.WriteLine($"  Address: 0x{ex.MismatchAddress.Value:X8}");
                    return 2;
                }

                // Exit DFU and jump to application
                try
                {
                    device.ExitDfuMode();
                    Console.WriteLine("Device reset to application mode.");
                }
                catch (DfuTransportException)
                {
                    // Expected — device resets and disconnects
                    Console.WriteLine("Device has reset (expected).");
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

        private static uint? ParseAddressArg(string[] args)
        {
            int idx = Array.IndexOf(args, "--address");
            if (idx < 0 || idx + 1 >= args.Length)
                return null;

            string val = args[idx + 1];
            if (val.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                val = val.Substring(2);

            return uint.TryParse(val, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out uint result)
                ? result
                : (uint?)null;
        }
    }
}
