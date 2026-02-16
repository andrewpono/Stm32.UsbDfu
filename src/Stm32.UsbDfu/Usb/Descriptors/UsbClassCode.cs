namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    /// <summary>
    /// USB base‑class codes (bDeviceClass / bInterfaceClass).
    /// First byte of the Class Code triple.
    /// For details see USB‑IF “Defined Class Codes” table, Rev. 2023‑09‑22.
    /// </summary>
    internal enum UsbClassCode : byte
    {
        /// <summary>
        /// 0x00 – Class information is provided in each Interface Descriptor
        /// (the device itself does not declare a fixed class).
        /// </summary>
        PerInterface = 0x00,

        /// <summary>0x01 – Audio Device Class.</summary>
        Audio = 0x01,

        /// <summary>0x02 – Communications &amp; CDC‑Control Device Class (CDC).</summary>
        CommunicationsAndCdcControl = 0x02,

        /// <summary>0x03 – Human Interface Device (HID) Class.</summary>
        HumanInterfaceDevice = 0x03,

        /// <summary>0x05 – Physical Device Class.</summary>
        Physical = 0x05,

        /// <summary>0x06 – Image / Still‑Imaging Device Class.</summary>
        Image = 0x06,

        /// <summary>0x07 – Printer Device Class.</summary>
        Printer = 0x07,

        /// <summary>0x08 – Mass‑Storage Device Class.</summary>
        MassStorage = 0x08,

        /// <summary>0x09 – Hub Device Class (device‑descriptor only).</summary>
        Hub = 0x09,

        /// <summary>0x0A – CDC‑Data Interface Class.</summary>
        CdcData = 0x0A,

        /// <summary>0x0B – Smart‑Card Device Class.</summary>
        SmartCard = 0x0B,

        /// <summary>0x0D – Content‑Security Device Class.</summary>
        ContentSecurity = 0x0D,

        /// <summary>0x0E – Video Device Class.</summary>
        Video = 0x0E,

        /// <summary>0x0F – Personal‑Healthcare Device Class.</summary>
        PersonalHealthcare = 0x0F,

        /// <summary>0x10 – Audio/Video Device Class.</summary>
        AudioVideo = 0x10,

        /// <summary>0x11 – Billboard Device Class (device‑descriptor only).</summary>
        Billboard = 0x11,

        /// <summary>0x12 – USB Type‑C Bridge Device Class.</summary>
        UsbTypeCBridge = 0x12,

        /// <summary>0x13 – USB Bulk‑Display‑Protocol Device Class.</summary>
        BulkDisplayProtocol = 0x13,

        /// <summary>0x14 – MCTP‑over‑USB Endpoint Device Class.</summary>
        MctpOverUsb = 0x14,

        /// <summary>0x3C – I3C Device Class.</summary>
        I3cDevice = 0x3C,

        /// <summary>0xDC – Diagnostic Device Class (may appear in device or interface descriptors).</summary>
        DiagnosticDevice = 0xDC,

        /// <summary>0xE0 – Wireless‑Controller Interface Class.</summary>
        WirelessController = 0xE0,

        /// <summary>0xEF – Miscellaneous Device / Interface Class.</summary>
        Miscellaneous = 0xEF,

        /// <summary>0xFE – Application‑Specific Interface Class.</summary>
        ApplicationSpecific = 0xFE,

        /// <summary>0xFF – Vendor‑Specific Device / Interface Class.</summary>
        VendorSpecific = 0xFF
    }
}

