using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    /// <summary>
    /// USB Device Descriptor
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal readonly struct FunctionalDescriptor
    {
        /// <summary>
        /// Size of USB Descriptor in Bytes.
        /// </summary>
        public readonly byte Length;

        /// <summary>
        /// USB Descriptor Type.
        /// </summary>
        public readonly UsbDescriptorType DescriptorType;

        /// <summary>
        /// Attributes supported by the device.
        /// </summary>
        public readonly DfuAttributes BmAttributes;

        /// <summary>
        /// Time, in milliseconds, that the device will wait after receipt of the DFU_DETACH request.
        /// If this time elapses without a USB reset, then the device will terminate the Reconfiguration phase
        /// and revert back to normal operation. This represents the maximum time that the device can wait
        /// (depending on its timers, etc.). The host may specify a shorter timeout in the DFU_DETACH request.
        /// </summary>
        public readonly ushort DetachTimeout;

        /// <summary>
        /// Transfer size that the device is capable of in bytes.
        /// </summary>
        public readonly ushort TransferSize;

        /// <summary>
        /// Binary Coded Decimal representation of the DFU Version supported by the device.
        /// </summary>
        public readonly ushort BcdDfuVersion;

        ////////////////////////////////////////////////////////////////////////////////////
        // Default ctor to fall back to
        ////////////////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// Creates a default functional descriptor falling back to default values 
        /// if real one cannot be obtained. 
        /// C# 7.3 does not allow paramteterless struct ctors.
        /// </summary>
        public FunctionalDescriptor(object dummy = default)
        {
            Length = (byte)Marshal.SizeOf<FunctionalDescriptor>();
            DescriptorType = UsbDescriptorType.ClassSpecific21h; //DFU Functional Descriptor
            BmAttributes = DfuAttributes.CanDnload | DfuAttributes.CanUpload | DfuAttributes.WillDetach;
            DetachTimeout = 0xff;
            TransferSize = 1024;
            BcdDfuVersion = 0; //version (indicate no read.)
        }

        ////////////////////////////////////////////////////////////////////////////////////
        // Convenience properties
        ////////////////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// download capable
        /// </summary>
        public bool CanDownload { get { return (BmAttributes & DfuAttributes.CanDnload) != 0; } }

        /// <summary>
        /// upload capable
        /// </summary>
        public bool CanUpload { get { return (BmAttributes & DfuAttributes.CanUpload) != 0; } }

        /// <summary>
        /// device is able to communicate via USB after Manifestation phase.
        /// </summary>
        public bool ManifestationTolerant { get { return (BmAttributes & DfuAttributes.ManifestationTolerant) != 0; } }

        /// <summary>
        /// Device will perform a bus detach-attach sequence when it receives a DFU_DETACH request.
        /// The host must not issue a USB Reset.
        /// </summary>
        public bool WillDetach { get { return (BmAttributes & DfuAttributes.WillDetach) != 0; } }
    }
}

