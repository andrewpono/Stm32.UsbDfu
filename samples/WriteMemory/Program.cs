// WriteMemory — Write a binary file to an arbitrary memory address.
//
// This sample writes raw data without high-level firmware update logic (no auto-erase,
// no verify, no DFUse layout awareness). The caller is responsible for erasing the
// target region beforehand if writing to flash.
//
// The sample queries the device's DFUse memory map and throws if the target region
// is not marked as writable.
//
// Usage: WriteMemory <address> <input.bin> [--erase]
//
// Examples:
//   WriteMemory 0x08000000 payload.bin              -- write without erase (caller pre-erased)
//   WriteMemory 0x08000000 payload.bin --erase      -- erase covered blocks, then write
//   WriteMemory 0x20000000 scratch.bin              -- write to RAM (no erase needed)

using Anp.Stm32.UsbDfu;
using Anp.Stm32.UsbDfu.Events;
using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Samples.WriteMemory
{
    class Program
    {
        static int Main(string[] args)
        {
            if (args.Length < 2 || args[0] == "--help")
            {
                Console.WriteLine("Usage: WriteMemory <address> <input.bin> [--erase]");
                Console.WriteLine();
                Console.WriteLine("  address     Target start address (hex, e.g. 0x08000000)");
                Console.WriteLine("  input.bin   Binary file to write");
                Console.WriteLine("  --erase     Erase flash blocks covering the target range before writing");
                return 1;
            }

            if (!TryParseUint(args[0], out uint address))
            {
                Console.Error.WriteLine($"Invalid address: {args[0]}");
                return 1;
            }

            string inputPath = args[1];
            if (!File.Exists(inputPath))
            {
                Console.Error.WriteLine($"File not found: {inputPath}");
                return 1;
            }

            bool erase = Array.Exists(args, a => a == "--erase");

            byte[] data = File.ReadAllBytes(inputPath);
            if (data.Length == 0)
            {
                Console.Error.WriteLine("Input file is empty.");
                return 1;
            }

            Console.WriteLine($"Input: {inputPath} ({data.Length} bytes)");
            Console.WriteLine($"Target: 0x{address:X8} .. 0x{address + (uint)data.Length - 1:X8}");
            Console.WriteLine();

            var devices = DfuDeviceDiscovery.Enumerate();

            if (devices.Count == 0)
            {
                Console.Error.WriteLine("No STM32 DFU devices found.");
                return 1;
            }

            using (var device = devices[0])
            {
                device.ProgressChanged += OnProgress;
                device.Open();

                Console.WriteLine($"Device: {device.DisplayName}");
                Console.WriteLine();

                // Verify the target region is writable according to the DFUse memory map.
                ValidateWritable(device, address, (uint)data.Length);

                if (erase)
                {
                    Console.WriteLine("Erasing...");
                    uint endAddress = address + (uint)data.Length - 1;
                    device.EraseFlashBlocks(address, endAddress);
                    Console.WriteLine();
                }

                Console.WriteLine("Writing...");
                device.WriteMemory(data, address);
                Console.WriteLine();

                Console.WriteLine("Write complete.");
            }

            return 0;
        }

        /// <summary>
        /// Checks the DFUse memory map and throws if the target range falls outside
        /// a writable region. This is a basic sanity check, not a full boundary validation.
        /// </summary>
        private static void ValidateWritable(DfuDevice device, uint address, uint length)
        {
            var regions = device.GetMemoryRegions();
            uint endAddress = address + length - 1;

            // Find any region whose blocks overlap the target range and are writable.
            bool writable = regions.Any(r =>
                r.Blocks.Any(b =>
                    b.StartAddress <= endAddress &&
                    b.StartAddress + b.Size - 1 >= address &&
                    b.Permissions.HasFlag(MemoryPermissions.Writable)));

            if (!writable)
            {
                throw new InvalidOperationException(
                    $"Address range 0x{address:X8}..0x{endAddress:X8} is not within a writable memory region.");
            }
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

        private static bool TryParseUint(string text, out uint result)
        {
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return uint.TryParse(text.Substring(2), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out result);

            return uint.TryParse(text, out result);
        }
    }
}
