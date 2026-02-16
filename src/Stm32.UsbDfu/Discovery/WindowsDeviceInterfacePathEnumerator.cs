using Anp.Stm32.UsbDfu.Interop.Win32;
using System;
using System.Collections.Generic;


namespace Anp.Stm32.UsbDfu.Discovery
{
    /// <summary>
    /// Provides methods for enumerating device interface paths for a specified device interface class on Windows
    /// systems.
    /// </summary>
    /// <remarks>This class is intended for internal use when interacting with Windows device interface APIs.
    /// It supports retrieving device interface paths that match a given interface GUID, typically used for device
    /// discovery or communication setup. All members are static and thread-safe.
    /// Windows native device discovery is Win32 API based and not specific to a backend (driver).</remarks>
    internal static class WindowsDeviceInterfacePathEnumerator
    {
        private const int maxEnumerationAttempts = 3;
        internal static readonly char[] separator = new[] { '\0' };

        internal static IReadOnlyList<string> EnumerateDevicePaths(Guid interfaceGuid)
        {
            var results = new List<string>();

            // CM_Get_Device_Interface_List_Size returns the required size (in characters) for a MULTI_SZ string.
            // The MULTI_SZ is terminated by an extra '\0' (i.e. ends with "\0\0").
            const int flags = CfgMgr32NativeMethods.CM_GET_DEVICE_INTERFACE_LIST_PRESENT;

            for (int attempt = 0; attempt < maxEnumerationAttempts; attempt++)
            {
                int cr = CfgMgr32NativeMethods.CM_Get_Device_Interface_List_Size(out int charCount, ref interfaceGuid, null, flags);
                if (cr != CfgMgr32NativeMethods.CR_SUCCESS || charCount <= 1)
                {
                    // should not be uncommented in production code, lots of noise.
                    //System.Diagnostics.Debug.WriteLine("No device interfaces found (device interface list size = 0)");

                    return results;
                }

                var buffer = new char[charCount];
                cr = CfgMgr32NativeMethods.CM_Get_Device_Interface_List(ref interfaceGuid, null, buffer, buffer.Length, flags);
                if (cr == CfgMgr32NativeMethods.CR_SUCCESS)
                {
                    // buffer is MULTI_SZ (null separated strings, double-null terminated)
                    var multiSz = new string(buffer);
                    var paths = multiSz.Split(separator, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var p in paths)
                    {
                        if (!string.IsNullOrWhiteSpace(p))
                            results.Add(p);
                    }
                    return results;
                }

                // If the device list changes between the size call and the list call, retry.
                if (cr != CfgMgr32NativeMethods.CR_BUFFER_SMALL)
                    return results;
            }

            return results;
        }
    }
}