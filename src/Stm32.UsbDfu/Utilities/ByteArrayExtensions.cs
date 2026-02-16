using Anp.Stm32.UsbDfu.Usb.Transport.Common;
using System;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Utilities
{
    internal static class ByteArrayExtensions
    {
        /// <summary>
        /// Converts a byte array to a fixed size managed struct.
        /// </summary>
        /// <typeparam name="T">Type of the resulting struct</typeparam>
        /// <param name="bytes">The struct data in raw bytes</param>
        /// <returns>The struct created by the byte array input</returns>
        internal static T ToStruct<T>(this byte[] bytes) where T : struct
        {
            if (bytes == null)
                throw new ArgumentNullException(nameof(bytes));

            if (bytes.Length != Marshal.SizeOf<T>())
                throw new ArgumentOutOfRangeException(nameof(bytes));

            using (var handle = new PinnedBuffer(bytes))
            {
                return Marshal.PtrToStructure<T>(handle.Address);
            }
        }

        /// <summary>
        /// Converts a fixed size struct to a byte array.
        /// </summary>
        /// <param name="structure">The structure to convert, must be all blittable</param>
        /// <returns>The struct data in raw bytes</returns>
        internal static byte[] ToBytes<T>(T structure) where T : struct
        {
            int size = Marshal.SizeOf(structure);
            byte[] arr = new byte[size];

            // This implementation is safe for blittable structs
            using (var handle = new PinnedBuffer(arr))
            {
                Marshal.StructureToPtr(structure, handle.Address, false);
            }
            return arr;
        }
    }
}

