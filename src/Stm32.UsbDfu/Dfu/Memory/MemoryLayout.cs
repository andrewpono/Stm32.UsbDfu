using Anp.Stm32.UsbDfu.Exceptions;
using System;
using System.Collections.Generic;
using System.Text;


namespace Anp.Stm32.UsbDfu.Dfu.Memory
{
    /// <summary>
    /// Represents a memory layout that may consist of non-contiguous blocks.
    /// Instances are mutable only during construction; once <see cref="Freeze"/> is called,
    /// the layout becomes immutable.
    /// </summary>
    public sealed class MemoryLayout
    {
        private readonly List<MemoryBlock> blocks;
        private readonly IReadOnlyList<MemoryBlock> readOnlyBlocks;
        private bool isFrozen;

        /// <summary>
        /// Layout name (may be empty).
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Blocks ordered by increasing start address.
        /// </summary>
        public IReadOnlyList<MemoryBlock> Blocks => readOnlyBlocks;

        /// <summary>
        /// Gets a value indicating whether this layout is a fallback when layout fetching failed.
        /// </summary>
        public bool IsFallbackLayout { get; }

        /// <summary>
        /// Total size of all blocks combined (not the address range span).
        /// For non-contiguous layouts, this is less than (EndAddress - StartAddress + 1).
        /// </summary>
        public uint Size { get; private set; }

        /// <summary>
        /// Start address of the first block, or 0 if no blocks exist.
        /// </summary>
        public uint StartAddress => blocks.Count == 0 ? 0u : blocks[0].StartAddress;

        /// <summary>
        /// End address of the last block (inclusive), or 0 if no blocks exist.
        /// </summary>
        public uint EndAddress
        {
            get
            {
                if (blocks.Count == 0)
                    return 0;

                // End of last block (inclusive), independent of <see cref="Size"/>.
                var last = blocks[blocks.Count - 1];

                if (last.Size == 0)
                    return last.StartAddress;

                ulong end = last.StartAddress + (ulong)last.Size - 1UL;

                if (end > uint.MaxValue)
                    throw new DfuException("Memory layout size exceeds addressable range.");

                return (uint)end;
            }
        }

        /// <summary>
        /// Total address span from first block start to last block end.
        /// </summary>
        /// <remarks>For contiguous layouts, this equals Size.
        /// For non-contiguous layouts, this is greater than Size.</remarks>
        public uint AddressSpan
        {
            get
            {
                if (blocks.Count == 0)
                    return 0;

                ulong span = (ulong)EndAddress - StartAddress + 1UL;

                if (span > uint.MaxValue)
                    throw new DfuException("Memory layout address span exceeds addressable range.");

                return (uint)span;
            }
        }

        internal MemoryLayout(string name = "", bool isFallbackLayout = false)
        {
            Name = name ?? string.Empty;
            IsFallbackLayout = isFallbackLayout;

            blocks = new List<MemoryBlock>();
            readOnlyBlocks = blocks.AsReadOnly();
            Size = 0;
        }

        /// <summary>
        /// Finalizes the layout and prevents any further mutation via <see cref="AppendBlock"/>.
        /// Calling this method multiple times is safe.
        /// </summary>
        internal void Freeze()
        {
            if (isFrozen)
                return;

            // Guarantee deterministic ordering for all downstream algorithms.
            if (blocks.Count > 1)
                blocks.Sort();

            isFrozen = true;
        }

        /// <summary>
        /// Appends a new block to the layout.
        /// Blocks do not need to be contiguous, but must not overlap.
        /// Blocks should be added in address order for optimal performance.
        /// </summary>
        internal void AppendBlock(MemoryBlock newBlock)
        {
            if (isFrozen)
                throw new InvalidOperationException("MemoryLayout is immutable once frozen.");

            if (newBlock.Size == 0)
                throw new ArgumentException("Memory block size must be non-zero.", nameof(newBlock));

            // Validate that the block end (inclusive) fits in 32-bit address space.
            // Allow endInclusive == uint.MaxValue (valid), but reject anything beyond.
            ulong endInclusive = (ulong)newBlock.StartAddress + newBlock.Size - 1UL;
            if (endInclusive > uint.MaxValue)
                throw new ArgumentException(
                $"New block at 0x{newBlock.StartAddress:X8} (size {newBlock.Size}) exceeds 32-bit address space.",
                nameof(newBlock));

            // Validate that new block doesn't overlap with existing blocks
            foreach (var existingBlock in blocks)
            {
                if (newBlock.OverlapsInAddressSpace(existingBlock))
                {
                    throw new ArgumentException(
                        $"New block at 0x{newBlock.StartAddress:X8} (size {newBlock.Size}) " +
                        $"overlaps with existing block at 0x{existingBlock.StartAddress:X8} (size {existingBlock.Size}).",
                        nameof(newBlock));
                }
            }

            ulong newSize = (ulong)Size + newBlock.Size;
            if (newSize > uint.MaxValue)
                throw new DfuException("Memory layout total size exceeds addressable range.");

            blocks.Add(newBlock);
            Size = (uint)newSize;

            // Keep blocks sorted by address for efficient lookup (cheap check).
            if (blocks.Count > 1 &&
                blocks[blocks.Count - 1].StartAddress < blocks[blocks.Count - 2].StartAddress)
            {
                blocks.Sort();
            }
        }

        /// <summary>
        /// Checks if the layout has gaps (non-contiguous blocks).
        /// </summary>
        internal bool HasGaps()
        {
            if (blocks.Count <= 1)
                return false;

            for (int i = 1; i < blocks.Count; i++)
            {
                ulong prevEndExclusive = (ulong)blocks[i - 1].StartAddress + blocks[i - 1].Size;
                ulong currentStart = blocks[i].StartAddress;

                if (prevEndExclusive != currentStart)
                    return true;  // Gap detected
            }

            return false;
        }

        /// <summary>
        /// Gets information about groups of contiguous memory blocks.
        /// Not used as layouts encountered so far have been contiguous.
        /// </summary>
        internal List<ContiguousBlockRange> GetContiguousBlockRanges()
        {
            var regions = new List<ContiguousBlockRange>();

            if (blocks.Count == 0)
                return regions;

            ContiguousBlockRange currentRegion = new ContiguousBlockRange(blocks[0].StartAddress);
            currentRegion.Blocks.Add(blocks[0]);

            for (int i = 1; i < blocks.Count; i++)
            {
                ulong prevEndExclusive = (ulong)blocks[i - 1].StartAddress + blocks[i - 1].Size;
                ulong currentStart = blocks[i].StartAddress;

                if (prevEndExclusive == currentStart)
                {
                    // Contiguous - add to current region
                    currentRegion.Blocks.Add(blocks[i]);
                }
                else
                {
                    // Gap - start new region
                    regions.Add(currentRegion);
                    currentRegion = new ContiguousBlockRange(blocks[i].StartAddress);
                    currentRegion.Blocks.Add(blocks[i]);
                }
            }

            // Add last region
            regions.Add(currentRegion);

            return regions;
        }

        /// <summary>
        /// Validates that address range is within layout bounds.
        /// </summary>
        internal void ValidateAddressRange(uint startAddress, uint endAddress)
        {
            if (startAddress > endAddress)
                throw new ArgumentException($"{nameof(startAddress)} must be <= {nameof(endAddress)}");

            if (blocks.Count == 0)
                throw new InvalidOperationException("Memory layout is empty.");

            if (startAddress < StartAddress)
                throw new ArgumentOutOfRangeException(nameof(startAddress),
                    $"{nameof(startAddress)} 0x{startAddress:X8} is outside memory layout " +
                    $"bounds [0x{StartAddress:X8}..0x{EndAddress:X8}].");

            if (endAddress > EndAddress)
                throw new ArgumentOutOfRangeException(nameof(endAddress),
                    $"{nameof(endAddress)} 0x{endAddress:X8} is outside memory layout " +
                    $"bounds [0x{StartAddress:X8}..0x{EndAddress:X8}].");

            // For non-contiguous layouts, verify range doesn't span gaps.
            if (HasGaps())
            {
                int firstBlockIdx = FindBlockIndex(startAddress);
                int lastBlockIdx = FindBlockIndex(endAddress);

                for (int i = firstBlockIdx; i < lastBlockIdx; i++)
                {
                    ulong currentEndExclusive = (ulong)blocks[i].StartAddress + blocks[i].Size;
                    ulong nextStart = blocks[i + 1].StartAddress;

                    if (currentEndExclusive != nextStart)
                    {
                        throw new ArgumentOutOfRangeException(nameof(endAddress),
                            $"Address range [0x{startAddress:X8}..0x{endAddress:X8}] spans " +
                            $"non-contiguous memory regions. Gap between 0x{currentEndExclusive:X8} and 0x{nextStart:X8}.");
                    }
                }
            }
        }

        internal int FindBlockIndex(uint address)
        {
            if (blocks.Count == 0)
                throw new InvalidOperationException("Memory layout not initialized.");

            ulong uaddr = address;

            for (int i = 0; i < blocks.Count; i++)
            {
                ulong bStart = blocks[i].StartAddress;
                ulong bEndExclusive = bStart + blocks[i].Size;

                if (uaddr >= bStart && uaddr < bEndExclusive)
                    return i;
            }

            throw new ArgumentOutOfRangeException(nameof(address), address,
                "Address is outside the device memory layout.");
        }

        /// <summary>
        /// Gets block-aligned boundaries for erase operation.
        /// </summary>
        internal (uint alignedStart, uint alignedEnd) GetBlockAlignedRange(uint startAddress, uint endAddress)
        {
            if (startAddress > endAddress)
                throw new ArgumentException($"{nameof(startAddress)} must be <= {nameof(endAddress)}");

            int firstBlockIdx = FindBlockIndex(startAddress);
            int lastBlockIdx = FindBlockIndex(endAddress);

            uint firstBlockStart = blocks[firstBlockIdx].StartAddress;

            var lastBlock = blocks[lastBlockIdx];

            if (lastBlock.Size == 0)
                return (firstBlockStart, lastBlock.StartAddress);

            ulong lastBlockEndInclusive = (ulong)lastBlock.StartAddress + lastBlock.Size - 1UL;

            if (lastBlockEndInclusive > uint.MaxValue)
                throw new DfuException("Memory layout size exceeds addressable range.");

            return (firstBlockStart, (uint)lastBlockEndInclusive);
        }

        /// <inheritdoc />
        public override string ToString() => ToString("", ": ", Environment.NewLine);

        /// <summary>
        /// Returns a string representation of the object with custom separators between property names and values.
        /// </summary>
        /// <remarks>The output includes the Name, StartAddress, EndAddress, and Size properties. The
        /// StartAddress and EndAddress values are formatted as eight-digit hexadecimal numbers prefixed with
        /// '0x'.</remarks>
        /// <param name="prefixSeparator">The string to insert before each property name in the output.</param>
        /// <param name="keyValueSeparator">The string to insert between each property name and its value.</param>
        /// <param name="suffixSeparator">The string to append after each property value.</param>
        /// <returns>A string that represents the object, with each property formatted using the specified separators.</returns>
        public string ToString(string prefixSeparator, string keyValueSeparator, string suffixSeparator)
        {
            StringBuilder sb = new StringBuilder();

            void Append(string name, object value)
            {
                var formattedValue = value is uint us ? $"0x{us:X8}" : value?.ToString() ?? string.Empty;
                sb.Append(prefixSeparator).Append(name)
                  .Append(keyValueSeparator).Append(formattedValue)
                  .Append(suffixSeparator);
            }

            Append(nameof(Name), Name);
            Append(nameof(StartAddress), StartAddress);
            Append(nameof(EndAddress), EndAddress);
            Append(nameof(Size), Size);

            return sb.ToString().Trim();
        }
    }
}
