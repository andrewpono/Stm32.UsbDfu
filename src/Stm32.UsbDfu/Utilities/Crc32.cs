using System;
using System.Text;

namespace Anp.Stm32.UsbDfu.Utilities
{
    internal static class Crc32
    {
        private const uint Polynomial = 0xEDB88320u;
        private static readonly uint[] Table = CreateTable();

        private static uint[] CreateTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint c = i;
                for (int bit = 0; bit < 8; bit++)
                    c = ((c & 1u) != 0u) ? ((c >> 1) ^ Polynomial) : (c >> 1);

                table[i] = c;
            }
            return table;
        }

        public static uint Compute(byte[] bytes, int offset, int count)
        {
            if (bytes == null)
                throw new ArgumentNullException(nameof(bytes));

            if (offset < 0)
                throw new ArgumentOutOfRangeException(nameof(offset));

            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            if ((long)offset + count > bytes.Length)
                throw new ArgumentOutOfRangeException(nameof(count));

            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < count; i++)
            {
                crc = (crc >> 8) ^ Table[(crc ^ bytes[offset + i]) & 0xFFu];
            }
            return ~crc;
        }

        public static uint Compute(string text)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));

            byte[] bytes = Encoding.UTF8.GetBytes(text);
            return Compute(bytes, 0, bytes.Length);
        }
    }
}


