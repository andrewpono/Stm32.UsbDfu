namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    /// <summary>
    /// USB descriptor types (consolidated from USB 2.0 §9.4, later ECNs,
    /// the OTG, Wireless-USB, DFU, eUSB2 and USB 3.x supplements).
    /// </summary>
    internal enum UsbDescriptorType : byte
    {
        // 0x00 is reserved by the specification – never place it in a header.

        #region --- Standard descriptors (USB 2.0 Table 9-5) --------------------------

        /// <summary>0x01 – Device descriptor (§9.6.1).</summary>
        Device = 0x01,

        /// <summary>0x02 – Configuration descriptor (§9.6.3).</summary>
        Configuration = 0x02,

        /// <summary>0x03 – String descriptor (§9.6.7).</summary>
        String = 0x03,

        /// <summary>0x04 – Interface descriptor (§9.6.5).</summary>
        Interface = 0x04,

        /// <summary>0x05 – Endpoint descriptor (§9.6.6).</summary>
        Endpoint = 0x05,

        /// <summary>0x06 – Device qualifier descriptor (§9.6.2).</summary>
        DeviceQualifier = 0x06,

        /// <summary>0x07 – Other-speed configuration descriptor (§9.6.4).</summary>
        OtherSpeedConfiguration = 0x07,

        /// <summary>0x08 – Interface power descriptor (optional/obsolete).</summary>
        InterfacePower = 0x08,

        #endregion

        #region --- OTG & post-2.0 ECNs ---------------------------------------------

        /// <summary>0x09 – OTG descriptor (OTG supplement).</summary>
        Otg = 0x09,

        /// <summary>0x0A – Debug descriptor (Debug Device Annex).</summary>
        Debug = 0x0A,

        /// <summary>0x0B – IAD descriptor (interface association).</summary>
        InterfaceAssociation = 0x0B,

        #endregion

        #region --- Wireless-USB & security ECNs ------------------------------------

        /// <summary>0x0C – Wireless-USB security descriptor.</summary>
        Security = 0x0C,

        /// <summary>0x0D – Wireless-USB key descriptor.</summary>
        Key = 0x0D,

        /// <summary>0x0E – Wireless-USB encryption-type descriptor.</summary>
        EncryptionType = 0x0E,

        #endregion

        #region --- Core 2.1 / USB 3.x framework ------------------------------------

        /// <summary>0x0F – BOS (binary object store) descriptor.</summary>
        Bos = 0x0F,

        /// <summary>0x10 – Device capability descriptor (part of BOS).</summary>
        DeviceCapability = 0x10,

        /// <summary>0x11 – Wireless endpoint companion descriptor.</summary>
        WirelessEndpointCompanion = 0x11,

        /// <summary>0x12 – eUSB2 isoch endpoint companion descriptor.</summary>
        EUsb2IsochEndpointCompanion = 0x12,

        #endregion

        #region --- Class / function-specific ---------------------------------------

        /*
        /// <summary>0x21 – HID descriptor; reused by DFU (functional) and Wireless-USB wire-adapter descriptors.</summary>
        Hid = 0x21,

        /// <summary>Alias for Hid (Wireless-USB wire-adapter).</summary>
        WireAdapter = Hid,

        /// <summary>Alias for Hid (DFU functional descriptor).</summary>
        DfuFunctional = Hid,

        /// <summary>0x22 – HID report descriptor; reused by Wireless-USB RPIPE.</summary>
        HidReport = 0x22,

        /// <summary>Alias for HidReport (Wireless-USB RPIPE).</summary>
        Rpipe = HidReport,

        /// <summary>0x23 – HID physical descriptor; reused by Wireless-USB radio control.</summary>
        HidPhysical = 0x23,

        /// <summary>Alias for HidPhysical (Wireless-USB radio control).</summary>
        CsRadioControl = HidPhysical,

        /// <summary>0x24 – Class-specific interface descriptor (also known as CS_INTERFACE/PIPE_USAGE).</summary>
        ClassSpecificInterface = 0x24,

        /// <summary>Alias for ClassSpecificInterface (PIPE_USAGE).</summary>
        PipeUsage = ClassSpecificInterface,

        /// <summary>0x25 – Class-specific endpoint descriptor (CS_ENDPOINT).</summary>
        ClassSpecificEndpoint = 0x25,
        */

        /// <summary>0x21 – Class-specific descriptor: HID, DFU (functional) or Wireless-USB wire-adapter.</summary>
        ClassSpecific21h = 0x21,

        /// <summary>0x22 – Class-specific descriptor: HID report or Wireless-USB RPIPE.</summary>
        ClassSpecific22h = 0x22,

        /// <summary>0x23 – Class-specific descriptor: HID physical or Wireless-USB radio control.</summary>
        ClassSpecific23h = 0x23,

        /// <summary>0x24 – Class-specific interface descriptor (also known as CS_INTERFACE/PIPE_USAGE).</summary>
        ClassSpecific24h = 0x24,

        /// <summary>0x25 – Class-specific endpoint descriptor (CS_ENDPOINT).</summary>
        ClassSpecific25h = 0x25,

        #endregion

        #region --- Hub descriptors --------------------------------------------------

        /// <summary>0x29 – Full/hi-speed hub descriptor.</summary>
        Hub = 0x29,

        /// <summary>0x2A – SuperSpeed hub descriptor (USB 3.x).</summary>
        SuperSpeedHub = 0x2A,

        #endregion

        #region --- SuperSpeed endpoint companions ----------------------------------

        /// <summary>0x30 – SS endpoint companion descriptor (USB 3.0 §9.6.7).</summary>
        SsEndpointCompanion = 0x30,

        /// <summary>0x31 – SSP isoch endpoint companion descriptor (USB 3.1 §9.6.8).</summary>
        SspIsochEndpointCompanion = 0x31

        #endregion
    }
}

