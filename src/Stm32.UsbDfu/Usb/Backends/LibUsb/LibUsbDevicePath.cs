using System;
using System.Globalization;


namespace Anp.Stm32.UsbDfu.Usb.Backends.LibUsb
{
    internal static class LibUsbDevicePath
    {
        // Example: "libusb:vid_0483&pid_df11:bus_001:addr_005"
        internal const string Prefix = "libusb:";

        private static readonly char[] separator = new[] { '/' };

        internal static string Format(byte bus, byte address, ushort vid, ushort pid)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}vid_{1:x4}&pid_{2:x4}:bus_{3:000}:addr_{4:000}",
                Prefix,
                vid,
                pid,
                bus,
                address);
        }

        internal static bool IsLibUsbPath(string devicePath)
        {
            return devicePath != null && devicePath.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool TryParseBusAddress(string devicePath, out byte bus, out byte address)
        {
            bus = 0;
            address = 0;

            if (string.IsNullOrEmpty(devicePath))
                return false;

            // Support both "libusb:...:bus_001:addr_005" and "libusb://001/005".
            if (devicePath.StartsWith("libusb://", StringComparison.OrdinalIgnoreCase))
            {
                var rest = devicePath.Substring("libusb://".Length);
                var parts = rest.Split(separator, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 &&
                    byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out bus) &&
                    byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out address))
                {
                    return true;
                }
                return false;
            }

            int busIdx = IndexOfToken(devicePath, "bus_");
            int addrIdx = IndexOfToken(devicePath, "addr_");

            if (busIdx < 0 || addrIdx < 0)
                return false;

            if (!TryReadDecimal(devicePath, busIdx + 4, out bus))
                return false;

            if (!TryReadDecimal(devicePath, addrIdx + 5, out address))
                return false;

            return true;
        }

        private static int IndexOfToken(string text, string token)
        {
            return text.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryReadDecimal(string text, int startIndex, out byte value)
        {
            value = 0;
            if (startIndex < 0 || startIndex >= text.Length)
                return false;

            int i = startIndex;
            int len = 0;
            while (i < text.Length && char.IsDigit(text[i]) && len < 3)
            {
                i++;
                len++;
            }

            if (len == 0)
                return false;

            string num = text.Substring(startIndex, len);
            return byte.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
    }
}

