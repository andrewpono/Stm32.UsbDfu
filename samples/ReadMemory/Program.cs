// ReadMemory — Read a range of device memory and save to file or display as hex.
//
// Usage: ReadMemory <address> <length> [output.bin]
//
// Examples:
//   ReadMemory 0x08000000 1024              — hex dump 1 KB from flash start
//   ReadMemory 0x08000000 65536 dump.bin    — save 64 KB to file
//   ReadMemory 0x1FFF7800 16               — read option bytes

using Anp.Stm32.UsbDfu;
using Anp.Stm32.UsbDfu.Events;
using System;
using System.Globalization;
using System.IO;

namespace Samples.ReadMemory
{
    class Program
    {
        static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("Usage: ReadMemory <address> <length> [output.bin]");
                Console.WriteLine();
                Console.WriteLine("  address   Start address (hex, e.g. 0x08000000)");
                Console.WriteLine("  length    Number of bytes to read (decimal or hex with 0x prefix)");
                Console.WriteLine("  output    Optional output file (omit for hex dump to console)");
                return 1;
            }

            if (!TryParseUint(args[0], out uint address))
            {
                Console.Error.WriteLine($"Invalid address: {args[0]}");
                return 1;
            }

            if (!TryParseInt(args[1], out int length) || length <= 0)
            {
                Console.Error.WriteLine($"Invalid length: {args[1]}");
                return 1;
            }

            string outputPath = args.Length > 2 ? args[2] : null;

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
                Console.WriteLine($"Reading {length} bytes from 0x{address:X8}...");
                Console.WriteLine();

                byte[] data = device.ReadMemory(address, length);

                if (outputPath != null)
                {
                    File.WriteAllBytes(outputPath, data);
                    Console.WriteLine($"Saved {data.Length} bytes to {outputPath}");
                }
                else
                {
                    HexDump(data, address);
                }
            }

            return 0;
        }

        private static void OnProgress(object sender, DfuProgressEventArgs e)
        {
            if (!e.IsIndeterminate)
                Console.Write($"\r  {e.Percentage,3}% — {e.Message}");

            if (e.Value == e.Maximum)
                Console.WriteLine();
        }

        private static void HexDump(byte[] data, uint baseAddress)
        {
            const int bytesPerLine = 16;

            for (int i = 0; i < data.Length; i += bytesPerLine)
            {
                int count = Math.Min(bytesPerLine, data.Length - i);

                // Address
                Console.Write($"  {(baseAddress + (uint)i):X8}  ");

                // Hex bytes
                for (int j = 0; j < bytesPerLine; j++)
                {
                    if (j == 8) Console.Write(" ");

                    if (j < count)
                        Console.Write($"{data[i + j]:X2} ");
                    else
                        Console.Write("   ");
                }

                // ASCII
                Console.Write(" |");
                for (int j = 0; j < count; j++)
                {
                    byte b = data[i + j];
                    Console.Write(b >= 0x20 && b < 0x7F ? (char)b : '.');
                }
                Console.WriteLine("|");
            }
        }

        private static bool TryParseUint(string text, out uint result)
        {
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return uint.TryParse(text.Substring(2), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out result);

            return uint.TryParse(text, out result);
        }

        private static bool TryParseInt(string text, out int result)
        {
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(text.Substring(2), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out result);

            return int.TryParse(text, out result);
        }
    }
}
