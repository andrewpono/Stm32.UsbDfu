using Anp.Stm32.UsbDfu.Utilities;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Configuration
{
    internal static class UsbBackendResolver
    {
        /// <summary>
        /// Normalizes a discovery backend mask:
        /// - Strips unknown bits
        /// - Resolves Auto(0) to platform defaults
        /// </summary>
        internal static UsbBackends NormalizeForDiscovery(UsbBackends requested)
        {
            requested &= UsbBackends.All;

            if (requested != UsbBackends.Auto)
                return requested;

            // Platform defaults for discovery:
            // - Windows: enumerate both WinUsb + StTub30 (and optionally LibUsb if desired)
            // - Non-Windows: LibUsb
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return UsbBackends.WindowsNative;

            return UsbBackends.LibUsb;
        }

        /// <summary>
        /// Chooses a single backend for opening a device.
        /// - Resolves Auto(0) using inference or platform preference
        /// - If multiple flags are provided, picks a stable best option
        /// </summary>
        internal static UsbBackends ChooseSingleForDeviceOpen(string devicePath, UsbBackends requested)
        {
            requested &= UsbBackends.All;

            if (requested == UsbBackends.Auto)
            {
                var inferred = DevicePathParser.InferBackend(devicePath) & UsbBackends.All;
                if (IsSingleFlag(inferred))
                    return inferred;

                // Stable platform preference for opening (must be SINGLE):
                return RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                    ? UsbBackends.WinUsb
                    : UsbBackends.LibUsb;
            }

            if (IsSingleFlag(requested))
                return requested;

            // If multiple requested: prefer what the path implies (if it’s among requested).
            var inferredFromPath = DevicePathParser.InferBackend(devicePath) & UsbBackends.All;
            if (IsSingleFlag(inferredFromPath) && (requested & inferredFromPath) == inferredFromPath)
                return inferredFromPath;

            // Otherwise pick a stable preference order.
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if ((requested & UsbBackends.WinUsb) != 0) return UsbBackends.WinUsb;
                if ((requested & UsbBackends.StTub30) != 0) return UsbBackends.StTub30;
            }

            if ((requested & UsbBackends.LibUsb) != 0) return UsbBackends.LibUsb;

            // If nothing usable remains, fall back.
            return RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? UsbBackends.WinUsb
                : UsbBackends.LibUsb;
        }

        internal static bool IsSingleFlag(UsbBackends value)
        {
            if (value == UsbBackends.Auto)
                return false;

            // Power-of-two check: single bit set means single backend
            int v = (int)value;
            return (v & (v - 1)) == 0;
        }
    }
}
