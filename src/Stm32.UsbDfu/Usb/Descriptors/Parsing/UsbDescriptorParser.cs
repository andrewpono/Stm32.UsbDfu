using Anp.Stm32.UsbDfu.Utilities;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors.Parsing
{
    internal static class UsbDescriptorParser
    {
        // Converts raw byte array to a structure of type T
        internal static T MarshalFromBytes<T>(byte[] raw) where T : struct
        {
            if (raw == null || raw.Length < DescriptorConstants.HeaderLength)
                throw new FormatException("Descriptor buffer too short.");

            // StringDescriptor size is set to a maximum descriptor length to fit any string.
            // A malformed string descriptor data that does not end with an EOL may cause the
            // marshaler to read past the buffer end, raising memory access violation exception.
            // Resize does nothing when sizes match (most descriptors).
            Array.Resize(ref raw, Marshal.SizeOf<T>());

            return raw.ToStruct<T>();
        }

        // Separates configuration descriptor data which contains multiple descriptors
        // into individual descriptors by reading first byte of each (length).
        // TODO: switch to Span<byte> when .NET Standard 2.1 or later is used:
        // return MemoryMarshal.Cast<byte, T>(raw.AsSpan()[..Marshal.SizeOf<T>()])[0];
        internal static List<byte[]> SplitDescriptorBlocks(byte[] data)
        {
            if (data == null || data.Length < DescriptorConstants.HeaderLength)
                throw new FormatException("Descriptor data too short.");

            List<byte[]> result = new List<byte[]>();
            for (int i = 0; i < data.Length; i++)
            {
                if (data[i] < DescriptorConstants.HeaderLength || i + data[i] > data.Length)
                    throw new FormatException($"Configuration descriptor data split error at offset {i}: 0x{data[i]:X2}");

                byte[] slice = new byte[data[i]];
                Array.Copy(data, i, slice, 0, data[i]);
                result.Add(slice);
                // jump to the next descriptor data block, stepping back for loop increment
                i += data[i] - 1;
            }
            return result;
        }
    }
}

