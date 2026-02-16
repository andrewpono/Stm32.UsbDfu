using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Usb.Backends.LibUsb;
using Anp.Stm32.UsbDfu.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;


namespace Anp.Stm32.UsbDfu.Discovery
{
    /// <summary>
    /// Unified device enumeration across all supported platforms and backends.
    ///
    /// Grouping rationale:
    /// - WinUsb/StTub30 enumeration is Windows-specific (CfgMgr32 device interface list).
    /// - LibUsb enumeration is backend-specific and is available on any OS where libusb-1.0 is present,
    ///   including Windows.
    /// </summary>
    internal static class DfuDeviceInfoEnumerator
    {
        /// <summary>
        /// Enumerates all DFU-capable devices matching the specified criteria.
        /// </summary>
        /// <param name="backends">Backends to enumerate (flags).</param>
        /// <param name="vendorId">Filter by vendor ID. Null to match all.</param>
        /// <param name="productId">Filter by product ID. Null to match all.</param>
        /// <returns>List of discovered devices.</returns>
        internal static IReadOnlyList<DfuDeviceInfo> Enumerate(
            UsbBackends backends,
            ushort? vendorId = null,
            ushort? productId = null)
        {
            Debug.Assert(Monitor.IsEntered(DiscoverySynchronization.EnumerationGate),
                    "Caller must hold EnumerationGate");

            backends = UsbBackendResolver.NormalizeForDiscovery(backends);

            var results = new List<DfuDeviceInfo>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Windows-specific backends (ignored on non-Windows).
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                EnumerateWindows(results, seenPaths, backends, vendorId, productId);
            }
            else
            {
                EnumerateNonWindows(results, seenPaths, backends, vendorId, productId);
            }

            return results;
        }

        #region Windows native backends (WinUsb / StTub30)

        private static void EnumerateWindows(
            List<DfuDeviceInfo> results,
            HashSet<string> seenPaths,
            UsbBackends backends,
            ushort? vendorId,
            ushort? productId)
        {
            if ((backends & UsbBackends.WinUsb) != 0)
            {
                EnumerateWindowsBackend(
                    results,
                    seenPaths,
                    WindowsDriverGuids.WinUsb,
                    UsbBackends.WinUsb,
                    vendorId,
                    productId);
            }

            if ((backends & UsbBackends.StTub30) != 0)
            {
                EnumerateWindowsBackend(
                    results,
                    seenPaths,
                    WindowsDriverGuids.StTub30,
                    UsbBackends.StTub30,
                    vendorId,
                    productId);
            }

            if ((backends & UsbBackends.LibUsb) != 0)
            {
                EnumerateLibUsb(results, seenPaths, vendorId, productId);
            }
        }

        private static void EnumerateNonWindows(
            List<DfuDeviceInfo> results,
            HashSet<string> seenPaths,
            UsbBackends backends,
            ushort? vendorId,
            ushort? productId)
        {
            if ((backends & UsbBackends.LibUsb) != 0)
            {
                EnumerateLibUsb(results, seenPaths, vendorId, productId);
            }
        }

        private static void EnumerateWindowsBackend(
            List<DfuDeviceInfo> results,
            HashSet<string> seenPaths,
            Guid interfaceGuid,
            UsbBackends backend,
            ushort? vendorId,
            ushort? productId)
        {
            IReadOnlyList<string> paths;

            try
            {
                paths = WindowsDeviceInterfacePathEnumerator.EnumerateDevicePaths(interfaceGuid);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to enumerate {backend} devices: {ex.Message}");
                return;
            }

            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path))
                    continue;

                // Skip duplicates (same device exposed via multiple interfaces)
                if (!seenPaths.Add(path))
                    continue;

                // Parse VID/PID from path
                var (vid, pid) = DevicePathParser.GetVidPidOrNull(path);

                // Apply VID filter
                if (vendorId.HasValue && vid.HasValue && vid.Value != vendorId.Value)
                    continue;

                // Apply PID filter
                if (productId.HasValue && pid.HasValue && pid.Value != productId.Value)
                    continue;

                // If we couldn't parse VID/PID and filters are specified, try string matching
                if (vendorId.HasValue && !vid.HasValue)
                {
                    string vidFilter = $"vid_{vendorId.Value:x4}";
                    if (path.IndexOf(vidFilter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }

                if (productId.HasValue && !pid.HasValue)
                {
                    string pidFilter = $"pid_{productId.Value:x4}";
                    if (path.IndexOf(pidFilter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }

                results.Add(new DfuDeviceInfo(path, backend, vid, pid));
            }
        }

        #endregion

        #region LibUsb backend

        private static void EnumerateLibUsb(
            List<DfuDeviceInfo> results,
            HashSet<string> seenPaths,
            ushort? vendorId,
            ushort? productId)
        {
            var paths = LibUsbDevicePathEnumerator.EnumerateDevicePaths(vendorId, productId);

            foreach (var path in paths)
            {
                // Parse the VID/PID embedded in the libusb device path so the discovered device
                // carries the actual identifiers even when vendorId/productId filters are null.
                var (vid, pid) = DevicePathParser.GetVidPidOrNull(path);

                // Defensive filter: LibUsbDeviceEnumerator already filters, but keep behavior consistent
                // with the Windows enumerators.
                if (vendorId.HasValue && vid.HasValue && vid.Value != vendorId.Value)
                    continue;

                if (productId.HasValue && pid.HasValue && pid.Value != productId.Value)
                    continue;

                if (seenPaths.Add(path))
                {
                    results.Add(new DfuDeviceInfo(path, UsbBackends.LibUsb, vid, pid));
                }
            }
        }

        #endregion
    }
}
