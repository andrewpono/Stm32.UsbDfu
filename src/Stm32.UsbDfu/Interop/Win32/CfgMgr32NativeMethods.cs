using System;
using System.Runtime.InteropServices;

namespace Anp.Stm32.UsbDfu.Interop.Win32
{
    internal static class CfgMgr32NativeMethods
    {
        // CONFIGRET codes (cfgmgr32.h)
        internal const int CR_SUCCESS = 0x00000000;
        internal const int CR_BUFFER_SMALL = 0x0000001A;

        // CM_Get_Device_Interface_List flags (cfgmgr32.h)
        internal const int CM_GET_DEVICE_INTERFACE_LIST_PRESENT = 0x00000000;
        internal const int CM_GET_DEVICE_INTERFACE_LIST_ALL_DEVICES = 0x00000001;

        /// <summary>
        /// Returns the required size, in characters, for a device interface list (MULTI_SZ) for the specified interface GUID.
        /// </summary>
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        internal static extern int CM_Get_Device_Interface_List_Size(
            out int pulLen,
            ref Guid InterfaceClassGuid,
            string pDeviceID,
            int ulFlags);

        /// <summary>
        /// Returns a device interface list (MULTI_SZ) for the specified interface GUID.
        /// The list is a set of null-terminated strings, terminated by an extra null character.
        /// </summary>
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        internal static extern int CM_Get_Device_Interface_List(
            ref Guid InterfaceClassGuid,
            string pDeviceID,
            [Out] char[] Buffer,
            int BufferLen,
            int ulFlags);
    }
}

