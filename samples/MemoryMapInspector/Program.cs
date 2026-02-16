// MemoryMapInspector — Open a device and display its DFUse memory layout.
//
// Shows all memory regions (flash, option bytes, OTP, etc.) with block
// addresses, sizes, and permission flags as reported by the device.

using Anp.Stm32.UsbDfu;
using Anp.Stm32.UsbDfu.Dfu.Memory;
using System;
using System.Collections.Generic;

namespace Samples.MemoryMapInspector
{
    class Program
    {
        static int Main(string[] args)
        {
            var devices = DfuDeviceDiscovery.Enumerate();

            if (devices.Count == 0)
            {
                Console.Error.WriteLine("No STM32 DFU devices found.");
                return 1;
            }

            using (var device = devices[0])
            {
                device.Open();

                Console.WriteLine($"Device: {device.DisplayName}");
                Console.WriteLine($"VID: 0x{device.VendorId:X4}  PID: 0x{device.ProductId:X4}");
                Console.WriteLine($"Backend: {device.BackendUsed}");
                Console.WriteLine();

                // List all memory region names
                IReadOnlyList<string> regionNames = device.GetMemoryRegionNames();
                Console.WriteLine($"Memory regions ({regionNames.Count}):");
                Console.WriteLine();

                // Parse and display each region's layout
                IReadOnlyList<MemoryLayout> regions = device.GetMemoryRegions();

                for (int r = 0; r < regions.Count; r++)
                {
                    MemoryLayout layout = regions[r];

                    Console.WriteLine($"  [{r}] {layout.Name}");
                    Console.WriteLine($"      Range: 0x{layout.StartAddress:X8} .. 0x{layout.EndAddress:X8}");
                    Console.WriteLine($"      Size:  {FormatSize(layout.Size)} ({layout.Blocks.Count} blocks)");

                    if (layout.AddressSpan != layout.Size)
                        Console.WriteLine($"      Span:  {FormatSize(layout.AddressSpan)} (non-contiguous)");

                    Console.WriteLine();

                    for (int b = 0; b < layout.Blocks.Count; b++)
                    {
                        MemoryBlock block = layout.Blocks[b];
                        uint endInclusive = block.StartAddress + block.Size - 1;

                        Console.WriteLine(
                            $"      Block {b,3}: 0x{block.StartAddress:X8}..0x{endInclusive:X8}  " +
                            $"{FormatSize(block.Size),10}  [{block.Permissions}]");
                    }

                    Console.WriteLine();
                }
            }

            return 0;
        }

        private static string FormatSize(uint bytes)
        {
            if (bytes >= 1024 * 1024)
                return $"{bytes / (1024 * 1024)} MB";
            if (bytes >= 1024)
                return $"{bytes / 1024} KB";
            return $"{bytes} B";
        }
    }
}
