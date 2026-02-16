using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Discovery;
using System;
using System.Collections.Generic;


namespace Anp.Stm32.UsbDfu
{
    /// <summary>
    /// Enumerates DFU-capable STM32 USB devices.
    /// </summary>
    public static class DfuDeviceDiscovery
    {
        // Discovery can be invoked from multiple call sites concurrently (e.g. UI refresh + watcher).
        // Serialize it to avoid reentrancy in native enumerators and during optional device probing.
        private static readonly object discoveryGate = DiscoverySynchronization.EnumerationGate;

        // Private shared defaults.
        private static DfuDiscoveryOptions defaultOptions = new DfuDiscoveryOptions();

        /// <summary>
        /// Configures the default options used for USB DFU device discovery and watcher.
        /// </summary>
        /// <remarks>This method is thread-safe. Changes to the default options affect all future
        /// discovery operations, but do not impact any operations already in progress.
        /// If <paramref name="configure"/> throws, state is left unchanged</remarks>
        /// <param name="configure">A delegate that receives a copy of the current default options to modify. 
        /// The changes made will be applied as the new defaults for subsequent discovery operations.</param>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="configure"/> is <see langword="null"/>.</exception>
        public static void ConfigureDefaults(Action<DfuDiscoveryOptions> configure)
        {
            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            lock (discoveryGate)
            {
                var copy = defaultOptions.Clone();
                configure(copy);
                defaultOptions = copy;
            }
        }

        /// <summary>
        /// Discovers and returns a list of DFU-capable USB devices that match the specified discovery options.
        /// </summary>
        /// <param name="options">An optional set of criteria used to filter and probe USB devices during discovery. 
        /// If null, default discovery options are used.</param>
        /// <returns>A read-only list of <see cref="DfuDevice"/> objects representing the USB devices found 
        /// that match the specified options. The list is empty if no matching devices are found.</returns>
        public static IReadOnlyList<DfuDevice> Enumerate(DfuDiscoveryOptions options = null)
        {
            lock (discoveryGate)
            {
                var effective = options ?? defaultOptions;

                // Snapshot values to keep a consistent view even if the
                // options instance is being mutated concurrently.
                var backendFilter = effective.AllowedBackends;
                var vendorId = effective.VendorId;
                var productId = effective.ProductId;
                var probeDeviceInfo = effective.ProbeDeviceInfo;

                var discovered = DfuDeviceInfoEnumerator.Enumerate(backendFilter, vendorId, productId);
                return BuildDeviceList(discovered, probeDeviceInfo);
            }
        }

        /// <summary>
        /// Internal: lightweight discovery used by polling watcher.
        /// Returns backend/path info without creating devices for all entries.
        /// Also returns the current "ProbeDeviceStrings" setting (shared defaults).
        /// </summary>
        internal static IReadOnlyList<DfuDeviceInfo> EnumerateDiscoveredDevicesSnapshot(out bool probeDeviceInfo)
        {
            lock (discoveryGate)
            {
                // Watcher always follows whatever discovery is using "now".
                var effective = defaultOptions;
                probeDeviceInfo = effective.ProbeDeviceInfo;

                return DfuDeviceInfoEnumerator.Enumerate(
                    effective.AllowedBackends,
                    effective.VendorId,
                    effective.ProductId);
            }
        }

        private static List<DfuDevice> BuildDeviceList(
            IReadOnlyList<DfuDeviceInfo> discovered,
            bool probeDeviceInfo)
        {
            var results = new List<DfuDevice>(discovered.Count);

            foreach (var info in discovered)
            {
                var device = new DfuDevice(
                    info.DevicePath,
                    info.Backend,
                    probeDeviceInfo: probeDeviceInfo);

                results.Add(device);
            }

            return results;
        }
    }
}