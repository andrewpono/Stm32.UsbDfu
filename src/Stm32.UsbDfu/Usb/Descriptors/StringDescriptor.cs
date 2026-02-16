using System.ComponentModel;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    /// <summary>
    /// USB String Descriptor (USB 2.0 §9.6.7).
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
    internal readonly struct StringDescriptor
    {
        /// <summary>
        /// Size of USB Descriptor in Bytes.
        /// </summary>
        [Description("Size of USB Descriptor in Bytes")]
        public readonly byte Length;

        /// <summary>
        /// USB Descriptor Type. Will show the type in the UI or a number if not recognized.
        /// </summary>
        [Description("USB Descriptor Type.")]
        public readonly UsbDescriptorType DescriptorType;

        /// <summary>
        /// String data in UTF-16 format.
        /// </summary>
        [Description("String data in UTF-16 format.")]
        // maximum length of a string descriptor: max descr length without Length and DescriptorType fields / 2 (UTF-16).
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = (DescriptorConstants.MaxLength - DescriptorConstants.HeaderLength) / sizeof(char))]
        public readonly string String;
    }
}

