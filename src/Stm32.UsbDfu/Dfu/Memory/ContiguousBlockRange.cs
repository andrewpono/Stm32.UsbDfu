using Anp.Stm32.UsbDfu.Exceptions;
using System.Collections.Generic;


namespace Anp.Stm32.UsbDfu.Dfu.Memory
{
    /// <summary>
    /// Represents a contiguous group of blocks within a memory layout.
    /// </summary>
    internal sealed class ContiguousBlockRange
    {
        internal uint StartAddress { get; }
        internal List<MemoryBlock> Blocks { get; }

        internal uint Size
        {
            get
            {
                ulong sum = 0;

                for (int i = 0; i < Blocks.Count; i++)
                    sum += Blocks[i].Size;

                if (sum > uint.MaxValue)
                    throw new DfuException("Memory region size exceeds addressable range.");

                return (uint)sum;
            }
        }

        internal uint EndAddress
        {
            get
            {
                if (Blocks.Count == 0)
                    return StartAddress;

                var lastBlock = Blocks[Blocks.Count - 1];

                if (lastBlock.Size == 0)
                    return lastBlock.StartAddress;

                ulong end = (ulong)lastBlock.StartAddress + lastBlock.Size - 1UL;

                if (end > uint.MaxValue)
                    throw new DfuException("Memory region size exceeds addressable range.");

                return (uint)end;
            }
        }

        internal ContiguousBlockRange(uint startAddress)
        {
            StartAddress = startAddress;
            Blocks = new List<MemoryBlock>();
        }
    }
}
