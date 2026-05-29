using Microsoft.Win32.SafeHandles;
using System;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Interop.Win32
{
    internal static class Win32NativeMethods
    {
        /// <summary>CreateFile : Open file for read</summary>
        internal const uint GENERIC_READ = 0x80000000;

        /// <summary>CreateFile : Open file for write</summary>
        internal const uint GENERIC_WRITE = 0x40000000;

        /// <summary>CreateFile : Open file for read</summary>
        internal const uint FILE_SHARE_READ = 0x00000001;

        /// <summary>CreateFile : Open file for write</summary>
        internal const uint FILE_SHARE_WRITE = 0x00000002;

        /// <summary>CreateFile : Do not share</summary>
        internal const uint FILE_SHARE_NONE = 0x00000000;

        /// <summary>CreateFile : Normal file</summary>
        internal const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

        /// <summary>CreateFile : Open handle for overlapped operations</summary>
        internal const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        /// <summary>CreateFile : Resource to be "created" must exist</summary>
        internal const uint OPEN_EXISTING = 3;

        /// <summary>
        /// Creates/opens a file, serial port, USB device... etc
        /// </summary>
        /// <param name="strName">Path to file/device to open</param>
        /// <param name="nAccess">Access mode. e.g. Read, write</param>
        /// <param name="nShareMode">Sharing mode</param>
        /// <param name="lpSecurity">Security details (can be null)</param>
        /// <param name="nCreationFlags">Specifies if the file is created or opened</param>
        /// <param name="nAttributes">Any extra attributes, e.g. open overlapped</param>
        /// <param name="lpTemplate">Not used</param>
        /// <returns></returns>
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern SafeFileHandle CreateFile(
            string strName,
            uint nAccess,
            uint nShareMode,
            IntPtr lpSecurity,
            uint nCreationFlags,
            uint nAttributes,
            IntPtr lpTemplate = default);

        /// <summary>
        /// DeviceIoControl API call. Pinned buffers are critical, fails occasionally otherwise.
        /// </summary>
        /// <param name="hDevice">handle to the device</param>
        /// <param name="dwIoControlCode">IO control code</param>
        /// <param name="lpInBuffer">pointer to the buffer with data to send</param>
        /// <param name="nInBufferSize">length of data to send</param>
        /// <param name="lpOutBuffer">pointer to the buffer for received data</param>
        /// <param name="nOutBufferSize">length of data to receive</param>
        /// <param name="lpBytesReturned">length of data to received</param>
        /// <param name="lpOverlapped">Optinal overlapped structure pointer</param>
        /// <returns>True if successful.</returns>
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        internal static extern bool DeviceIoControl(
            SafeFileHandle hDevice,
            int dwIoControlCode,
            IntPtr lpInBuffer,
            int nInBufferSize,
            IntPtr lpOutBuffer,
            int nOutBufferSize,
            out int lpBytesReturned,
            IntPtr lpOverlapped = default);
    }
}

