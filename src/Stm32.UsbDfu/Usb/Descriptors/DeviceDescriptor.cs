using System.ComponentModel;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    /// <summary>
    /// USB Device Descriptor (USB 2.0 §9.6.1).
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal readonly struct DeviceDescriptor
    {
        /// <summary>
        /// Size of USB Descriptor in Bytes.
        /// </summary>
        [Description("Size of USB Descriptor in Bytes")]
        public readonly byte Length;

        /// <summary>
        /// USB Descriptor Type.
        /// </summary>
        [Description("USB Descriptor Type.")]
        public readonly UsbDescriptorType DescriptorType;

        /// <summary>
        /// USB Specification Release Number in Binary-Coded Decimal (BCD) format (major.minorsub).
        /// </summary>
        [Description("USB Specification Release Number in Binary-Coded Decimal (BCD) format.")]
        public readonly ushort BcdUSB;

        /// <summary>
        /// USB Device Class Code.
        /// </summary>
        [Description("USB Device Class Code.")]
        public readonly UsbClassCode DeviceClass;

        /// <summary>
        /// USB Device Subclass Code.   
        /// </summary>
        [Description("USB Device Subclass Code.")]
        public readonly byte DeviceSubClass;

        /// <summary>
        /// USB Device Protocol Code.
        /// </summary>
        [Description("USB Device Protocol Code.")]
        public readonly byte DeviceProtocol;

        /// <summary>
        /// Maximum Packet Size for Endpoint 0.
        /// </summary>
        [Description("Maximum Packet Size for Endpoint 0.")]
        public readonly byte MaxPacketSize0;

        /// <summary>
        /// Vendor ID assigned by the USB Implementers Forum (USB-IF).
        /// </summary>
        [Description("Vendor ID assigned by the USB-IF.")]
        public readonly ushort IdVendor;

        /// <summary>
        /// Product ID assigned by the manufacturer.
        /// </summary>
        [Description("Product ID assigned by the manufacturer.")]
        public readonly ushort IdProduct;

        /// <summary>
        /// Device Release Number in Binary-Coded Decimal (BCD) format.
        /// </summary>
        [Description("Device Release Number in Binary-Coded Decimal (BCD) format.")]
        public readonly ushort BcdDevice;

        /// <summary>
        /// Index of String Descriptor that describes the manufacturer.
        /// </summary>
        [Description("Index of String Descriptor that describes the manufacturer.")]
        public readonly byte IManufacturer;

        /// <summary>
        /// Index of String Descriptor that describes the product.
        /// </summary>
        [Description("Index of String Descriptor that describes the product.")]
        public readonly byte IProduct;

        /// <summary>
        /// Index of String Descriptor that describes the device serial number.
        /// </summary>
        [Description("Index of String Descriptor that describes the device serial number.")]
        public readonly byte ISerialNumber;

        /// <summary>
        /// Number of possible configurations for the device.
        /// </summary>
        [Description("Number of possible configurations for the device.")]
        public readonly byte NumConfigurations;
    }
}

