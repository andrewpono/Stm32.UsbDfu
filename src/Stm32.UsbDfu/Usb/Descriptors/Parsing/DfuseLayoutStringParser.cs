using Anp.Stm32.UsbDfu.Dfu.Memory;
using System;
using System.Globalization;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors.Parsing
{
    internal static class DfuseLayoutStringParser
    {
        internal static readonly char[] separator = new[] { ',' };

        private const char minPermCharLower = 'a';
        private const char maxPermCharLower = 'g';
        private const char minPermCharUpper = 'A';
        private const char maxPermCharUpper = 'G';

        // Parses string descriptor into a memory layout.
        // Handles Flash, OTP, Option Bytes etc.
        internal static MemoryLayout ParseLayout(string dfuseFormat)
        {
            if (string.IsNullOrWhiteSpace(dfuseFormat))
                throw new ArgumentException("DFUse memory layout description is empty.", nameof(dfuseFormat));

            int maxLayoutStringLength = DescriptorConstants.MaxStringLength;
            if (dfuseFormat.Length > maxLayoutStringLength)
                throw new ArgumentException(
                    $"DFUse layout string exceeds maximum length of {maxLayoutStringLength} characters.",
                    nameof(dfuseFormat));

            // Trim trailing NULs
            int nul = dfuseFormat.IndexOf('\0');
            if (nul >= 0)
                dfuseFormat = dfuseFormat.Substring(0, nul);

            dfuseFormat = dfuseFormat.Trim();

            // Expected: "@<name>/<addr>/<segments>" or "@<name>/<addr1>/<segments>/<addr2>/<segments>"
            if (dfuseFormat.Length == 0 || dfuseFormat[0] != '@')
                throw new ArgumentException(
                    $"The DFU device has invalid DFUse memory layout description ({dfuseFormat}).",
                    nameof(dfuseFormat));

            int firstSlash = dfuseFormat.IndexOf('/');
            if (firstSlash < 0)
                throw new ArgumentException(
                    $"The DFU device has invalid DFUse memory layout description ({dfuseFormat}).",
                    nameof(dfuseFormat));

            string name = dfuseFormat.Substring(1, firstSlash - 1).Trim();
            if (name.Length == 0)
                name = "Unnamed";

            var layout = new MemoryLayout(name);

            // Parse remaining: /<addr>/<segments> potentially repeated
            string remainder = dfuseFormat.Substring(firstSlash + 1);

            ParseAddressRegions(remainder, layout);

            if (layout.Blocks.Count == 0)
                throw new ArgumentException(
                    $"The DFU device has invalid DFUse memory layout description ({dfuseFormat}).",
                    nameof(dfuseFormat));

            layout.Freeze();
            return layout;
        }

        /// <summary>
        /// Parses one or more address regions from the descriptor string.
        /// </summary>
        private static void ParseAddressRegions(string remainder, MemoryLayout layout)
        {
            int pos = 0;

            //Format: < addr >/< segments >/< addr >/< segments >/ ...

            while (pos < remainder.Length)
            {
                // Skip leading slash
                if (remainder[pos] == '/')
                    pos++;

                if (pos >= remainder.Length)
                    break;

                // Find next slash
                int nextSlash = remainder.IndexOf('/', pos);
                if (nextSlash < 0)
                    throw new ArgumentException($"Invalid format: expected address after '/' in: {remainder}");

                // Extract and parse address
                string addressPart = remainder.Substring(pos, nextSlash - pos).Trim();
                if (addressPart.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    addressPart = addressPart.Substring(2);

                if (!uint.TryParse(addressPart, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint address32))
                    throw new ArgumentException($"Invalid address: {addressPart}");

                ulong address = address32;

                pos = nextSlash + 1;

                // Find segments for this address (up to next address or end)
                // Next address is indicated by: /<hex_number>/
                string segmentsPart;
                int segmentsEnd = FindNextAddressStart(remainder, pos);

                if (segmentsEnd < 0)
                {
                    // No more addresses, take rest of string
                    segmentsPart = remainder.Substring(pos);
                    pos = remainder.Length;
                }
                else
                {
                    segmentsPart = remainder.Substring(pos, segmentsEnd - pos);
                    pos = segmentsEnd;
                }

                // Parse segments for this address
                ParseSegments(segmentsPart, ref address, layout);
            }
        }

        private static int FindNextAddressStart(string text, int startPos)
        {
            // Pattern: /<hex_address>/
            // Address is hex digits, optionally prefixed with 0x.
            // Segments contain '*', addresses don't.

            int slashPos = text.IndexOf('/', startPos);

            while (slashPos >= 0 && slashPos < text.Length - 1)
            {
                // Find the closing slash
                int nextSlash = text.IndexOf('/', slashPos + 1);
                if (nextSlash < 0)
                    break;

                // Extract candidate between slashes
                string candidate = text.Substring(slashPos + 1, nextSlash - slashPos - 1).Trim();

                if (IsLikelyAddress(candidate))
                    return slashPos;

                slashPos = nextSlash;
            }

            return -1;
        }

        private static bool IsLikelyAddress(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            // Segments contain '*', addresses don't
            if (text.IndexOf('*') >= 0)
                return false;

            // Strip optional 0x prefix
            string hex = text;
            if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                hex = hex.Substring(2);

            if (hex.Length == 0)
                return false;

            // Must be all hex digits
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                bool isHex = (c >= '0' && c <= '9') ||
                             (c >= 'a' && c <= 'f') ||
                             (c >= 'A' && c <= 'F');
                if (!isHex)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Parses segments at a given address. Address is passed by ref and updated as blocks are added.
        /// </summary>
        private static void ParseSegments(string segmentsPart, ref ulong address, MemoryLayout layout)
        {
            foreach (string rawSeg in segmentsPart.Split(separator, StringSplitOptions.RemoveEmptyEntries))
            {
                string seg = rawSeg.Trim();
                if (seg.Length == 0)
                    continue;

                // Segment format: "<count>*<size><unit?><perm>"
                // Examples: "04*016Kg", "01*064Kg", "07*128Kg"
                int star = seg.IndexOf('*');
                if (star <= 0 || star >= seg.Length - 1)
                    throw new ArgumentException(
                        $"The DFU device has invalid DFUse segment format: {seg}",
                        nameof(segmentsPart));

                string countPart = seg.Substring(0, star).Trim();
                string sizeUnitPerm = seg.Substring(star + 1).Trim();

                if (!int.TryParse(countPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int blockCount) || blockCount <= 0)
                    throw new ArgumentException(
                        $"The DFU device has invalid DFUse segment count: {seg}",
                        nameof(segmentsPart));

                if (sizeUnitPerm.Length < 2)
                    throw new ArgumentException(
                        $"The DFU device has invalid DFUse segment size/perm: {seg}",
                        nameof(segmentsPart));

                char permChar = sizeUnitPerm[sizeUnitPerm.Length - 1];
                bool permOk =
                    (permChar >= minPermCharLower && permChar <= maxPermCharLower) ||
                    (permChar >= minPermCharUpper && permChar <= maxPermCharUpper);

                if (!permOk)
                    throw new ArgumentException(
                        $"The DFU device has invalid DFUse permission code: {seg}",
                        nameof(segmentsPart));

                // DFUse encodes permissions in low 3 bits of the ASCII char (a..g)
                MemoryPermissions perm = (MemoryPermissions)(permChar & 0x7);

                string sizeAndUnit = sizeUnitPerm.Substring(0, sizeUnitPerm.Length - 1).Trim();
                if (sizeAndUnit.Length == 0)
                    throw new ArgumentException(
                        $"The DFU device has invalid DFUse segment size: {seg}",
                        nameof(segmentsPart));

                char unitChar = '\0';
                char last = sizeAndUnit[sizeAndUnit.Length - 1];
                if (last == 'K' || last == 'k' || last == 'M' || last == 'm' || last == 'B' || last == 'b')
                {
                    unitChar = last;
                    sizeAndUnit = sizeAndUnit.Substring(0, sizeAndUnit.Length - 1).Trim();
                }

                if (!ulong.TryParse(sizeAndUnit, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong blockSize64) || blockSize64 == 0)
                    throw new ArgumentException(
                        $"The DFU device has invalid DFUse segment size: {seg}",
                        nameof(segmentsPart));

                switch (unitChar)
                {
                    case 'B':
                    case 'b':
                        // Bytes - no conversion
                        break;
                    case 'K':
                    case 'k':
                        blockSize64 <<= 10; // KiB
                        break;
                    case 'M':
                    case 'm':
                        blockSize64 <<= 20; // MiB
                        break;
                }

                if (blockSize64 > uint.MaxValue)
                    throw new ArgumentException(
                    $"The DFU device reported a segment block size too large for 32-bit addressing: {blockSize64}.",
                    nameof(segmentsPart));

                uint blockSize = (uint)blockSize64;

                // Add blocks to layout
                for (int i = 0; i < blockCount; i++)
                {
                    if (address > uint.MaxValue)
                        throw new ArgumentException(
                        $"DFUse layout exceeds 32-bit address space (next start=0x{address:X}).",
                        nameof(segmentsPart));

                    ulong endExclusive = address + blockSize; // may be uint.MaxValue+1 (valid as end-exclusive)
                    if (endExclusive > (uint.MaxValue + 1UL))
                        throw new ArgumentException(
                        $"DFUse layout exceeds 32-bit address space (endExclusive=0x{endExclusive:X}).",
                        nameof(segmentsPart));

                    layout.AppendBlock(new MemoryBlock((uint)address, blockSize, perm));
                    address = endExclusive;
                }
            }
        }
    }
}

