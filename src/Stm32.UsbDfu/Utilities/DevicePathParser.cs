using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Discovery;
using System;
using System.Globalization;


namespace Anp.Stm32.UsbDfu.Utilities
{
    /// <summary>
    /// Parses device paths to extract VID, PID, and other identifiers.
    /// </summary>
    internal static class DevicePathParser
    {
        private const int IdHexLength = 4;

        /// <summary>
        /// Extracts VID and PID from a device path string.
        /// </summary>
        /// <remarks>
        /// Supports standard Windows USB hardware ID format (e.g., USB\VID_0483&amp;PID_DF11)
        /// and libusb path format.
        /// </remarks>
        /// <param name="devicePath">Device path to parse.</param>
        /// <returns>Tuple of (VID, PID), either or both may be null if not found.</returns>
        internal static (ushort? vid, ushort? pid) GetVidPidOrNull(string devicePath)
        {
            if (string.IsNullOrWhiteSpace(devicePath))
                return (null, null);

            var vid = ParseHexToken(devicePath, "vid_", IdHexLength);
            var pid = ParseHexToken(devicePath, "pid_", IdHexLength);

            return (vid, pid);
        }

        /// <summary>
        /// Extracts a class GUID from a device path string.
        /// </summary>
        /// <param name="devicePath">Device path to parse.</param>
        /// <returns>GUID if found, otherwise null.</returns>
        internal static Guid? GetClassGuidOrNull(string devicePath)
        {
            if (string.IsNullOrWhiteSpace(devicePath))
                return null;

            // Look for GUID in braces from the end (e.g., {dee824ef-729b-4a0e-9c14-b7117d33a817})
            int start = devicePath.LastIndexOf('{');
            int end = devicePath.LastIndexOf('}');

            if (start < 0 || end < 0 || end <= start + 1)
                return null;

            string guidStr = devicePath.Substring(start, end - start + 1);

            return Guid.TryParse(guidStr, out Guid result) ? result : (Guid?)null;
        }

        /// <summary>
        /// Infers the USB backend from a device path.
        /// </summary>
        /// <param name="devicePath">Device path to analyze.</param>
        /// <returns>Inferred backend kind, or Auto if not determinable.</returns>
        internal static UsbBackends InferBackend(string devicePath)
        {
            if (string.IsNullOrWhiteSpace(devicePath))
                return UsbBackends.Auto;

            // LibUsb paths start with "libusb:"
            if (devicePath.StartsWith("libusb:", StringComparison.OrdinalIgnoreCase))
                return UsbBackends.LibUsb;

            // Windows paths contain interface GUID
            var guid = GetClassGuidOrNull(devicePath);
            if (!guid.HasValue)
                return UsbBackends.Auto;

            if (guid.Value == WindowsDriverGuids.WinUsb)
                return UsbBackends.WinUsb;

            if (guid.Value == WindowsDriverGuids.StTub30)
                return UsbBackends.StTub30;

            return UsbBackends.Auto;
        }

        /// <summary>
        /// Parses a hexadecimal token from a string following a key prefix.
        /// </summary>
        private static ushort? ParseHexToken(string text, string key, int length)
        {
            int keyIndex = text.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            if (keyIndex < 0)
                return null;

            int start = keyIndex + key.Length;
            if (start + length > text.Length)
                return null;

            string hex = text.Substring(start, length);

            return ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort value)
                ? value
                : (ushort?)null;
        }
    }
}

