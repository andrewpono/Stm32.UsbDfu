namespace Anp.Stm32.UsbDfu.Dfu.Protocol
{
    /// <summary>
    /// Error codes returned by a DFU-capable device.
    /// </summary>
    internal enum DfuError : byte
    {
        /// <summary>No error condition is present.</summary>
        Ok = 0x00,

        /// <summary>File is not targeted for use by this device.</summary>
        Target = 0x01,

        /// <summary>File is for this device but fails some vendor-specific verification test.</summary>
        File = 0x02,

        /// <summary>Device is unable to write memory.</summary>
        Write = 0x03,

        /// <summary>Device is unable to erase memory.</summary>
        Erase = 0x04,

        /// <summary>Memory erase check failed.</summary>
        CheckErased = 0x05,

        /// <summary>Program memory function failed.</summary>
        Prog = 0x06,

        /// <summary>Programmed memory failed verification.</summary>
        Verify = 0x07,

        /// <summary>Cannot program memory due to received address that is out of range.</summary>
        Address = 0x08,

        /// <summary>Received DFU_DNLOAD with wLength = 0, but device does not think it has all of the data yet.</summary>
        NotDone = 0x09,

        /// <summary>Device's firmware is corrupt. It cannot return to run-time (non-DFU) operations.</summary>
        Firmware = 0x0A,

        /// <summary>iString indicates a vendor-specific error.</summary>
        Vendor = 0x0B,

        /// <summary>Device detected unexpected USB reset signaling.</summary>
        USB = 0x0C,

        /// <summary>Device detected unexpected power-on reset.</summary>
        POR = 0x0D,

        /// <summary>Something went wrong.</summary>
        Unknown = 0x0E,

        /// <summary>Device stalled an unexpected request.</summary>
        StalledPkt = 0x0F
    }
}

