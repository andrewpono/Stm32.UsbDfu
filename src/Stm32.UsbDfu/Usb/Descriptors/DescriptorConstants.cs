using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    internal static class DescriptorConstants
    {
        // Descriptor length field is a byte, so maximum length is 255 bytes.
        // Storing int to avoid frequent casting and accidental narrowing.
        internal const int MaxLength = byte.MaxValue;

        // Descriptor header: length + type fields.
        internal const int HeaderLength = 2;

        // Offsets of fields in the descriptor header.
        internal const int LengthFieldOffset = 0;
        internal const int TypeFieldOffset = 1;

        // Size of the device descriptor
        internal const int DeviceDescriptorSize = 18;

        // Configuration descriptor header (fixed), the rest is variable size data.
        internal const int ConfigDescriptorHeaderSize = 9;

        // For unknown length descriptors use an oversized arbitrary buffer.
        // Value comes from prior art by STM.
        internal const int MaxBufferSize = 512;

        // USB string descripror US English language ID.
        internal const ushort DefaultLanguageId = 0x0409;

        // Cache default functional descriptor to fall back to.
        // Do not call the default descriptor, use custom one.
        internal static readonly FunctionalDescriptor DefaultFunctionalDescriptor
            = new FunctionalDescriptor(dummy: null);

        // Size of the functional descriptor structure.
        internal static readonly int FunctionalDescriptorSize = Marshal.SizeOf<FunctionalDescriptor>();

        // Maximum string length in characters, accounting for header length.
        internal static readonly int MaxStringLength = (byte.MaxValue - HeaderLength) / sizeof(char);
    }
}

