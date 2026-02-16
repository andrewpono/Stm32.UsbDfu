using System;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Dfu.Protocol
{
    // This struct relies on little-endian byte order for proper marshaling.
    // All target platforms (x86, x64, ARM) are little-endian.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal readonly struct DfuStatus
    {
        /// <summary>
        /// Error code.
        /// </summary>
        public readonly DfuError Error;

        /// <summary>
        /// An indication of the status resulting from the execution of the most recent request.
        /// Packed to match USB DFU Status structure: 
        /// bytes 1-3: bwPollTimeout (24-bit), 
        /// byte 4: bState (8-bit).
        /// </summary>
        private readonly uint pollTimeout24_state8;

        /// <summary>
        /// Index of status description in string table.
        /// </summary>
        public readonly byte iString;


        ////////////////////////////////////////////////////////////
        // Convenience properties, not part of the struct
        ////////////////////////////////////////////////////////////

        /// <summary>
        /// Total size of this structure in bytes.
        /// </summary>
        public static readonly int Size = Marshal.SizeOf<DfuStatus>();

        /// <summary>
        /// Minimum time, in milliseconds, that the host should wait 
        /// before sending a subsequent DFU_GETSTATUS request.
        /// </summary>
        public int PollTimeout { get => (int)(pollTimeout24_state8 & 0xFFFFFF); }

        /// <summary>
        /// An indication of the state that the device is going to enter 
        /// immediately following transmission of this response.
        /// (By the time the host receives this information, 
        /// this is the current state of the device.)
        /// </summary>
        public DfuState State { get => (DfuState)(pollTimeout24_state8 >> 24); }

        // Just in case
        static DfuStatus()
        {
            if (!BitConverter.IsLittleEndian)
                throw new PlatformNotSupportedException(
                    "DfuStatus struct requires little-endian architecture");
        }
    }
}

