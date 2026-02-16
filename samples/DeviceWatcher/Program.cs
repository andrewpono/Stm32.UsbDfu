// DeviceWatcher — Monitor for STM32 DFU devices connecting and disconnecting.
//
// Runs until Enter is pressed. Demonstrates DfuDeviceWatcher with shared
// discovery defaults and device probing on arrival.

using Anp.Stm32.UsbDfu;
using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Events;
using System;

namespace Samples.DeviceWatcher
{
    class Program
    {
        static void Main(string[] args)
        {
            // Configure shared discovery defaults.
            // These are used by both DfuDeviceDiscovery.Enumerate() and DfuDeviceWatcher.
            DfuDeviceDiscovery.ConfigureDefaults(options =>
            {
                options.VendorId = 0x0483;
                options.ProductId = 0xDF11;
                options.ProbeDeviceInfo = true;   // Read product name / serial on arrival
            });

            Console.WriteLine("Watching for STM32 DFU devices. Press Enter to stop.");
            Console.WriteLine();

            // List devices already connected
            var existing = DfuDeviceDiscovery.Enumerate();
            if (existing.Count > 0)
            {
                Console.WriteLine($"Already connected ({existing.Count}):");
                foreach (var d in existing)
                {
                    PrintDevice(d);
                    d.Dispose();
                }
                Console.WriteLine();
            }

            // Start watching
            using (var watcher = new DfuDeviceWatcher(pollInterval: TimeSpan.FromSeconds(2)))
            {
                watcher.DeviceArrived += OnDeviceArrived;
                watcher.DeviceRemoved += OnDeviceRemoved;
                watcher.Start();

                Console.ReadLine();

                watcher.Stop();
            }

            Console.WriteLine("Stopped.");
        }

        private static void OnDeviceArrived(object sender, DfuDeviceArrivedEventArgs e)
        {
            Console.WriteLine($"+ ARRIVED:");
            PrintDevice(e.Device);
        }

        private static void OnDeviceRemoved(object sender, DfuDeviceRemovedEventArgs e)
        {
            Console.WriteLine($"- REMOVED: {e.DevicePath}");
            Console.WriteLine();
        }

        private static void PrintDevice(DfuDevice device)
        {
            Console.WriteLine($"    Name:    {device.ProductName}");
            Console.WriteLine($"    Display: {device.DisplayName}");

            if (device.VendorId.HasValue)
                Console.WriteLine($"    VID:     0x{device.VendorId:X4}");
            if (device.ProductId.HasValue)
                Console.WriteLine($"    PID:     0x{device.ProductId:X4}");

            if (!string.IsNullOrEmpty(device.SerialNumber))
                Console.WriteLine($"    Serial:  {device.SerialNumber}");

            Console.WriteLine($"    Backend: {device.BackendUsed}");
            Console.WriteLine($"    Path:    {device.DevicePath}");
            Console.WriteLine();
        }
    }
}
