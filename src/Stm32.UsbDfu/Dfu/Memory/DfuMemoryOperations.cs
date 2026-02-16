using Anp.Stm32.UsbDfu.Dfu.Protocol;
using Anp.Stm32.UsbDfu.Events;
using Anp.Stm32.UsbDfu.Exceptions;
using Anp.Stm32.UsbDfu.Usb.Descriptors;
using System;


namespace Anp.Stm32.UsbDfu.Dfu.Memory
{
    /// <summary>
    /// Provides high-level memory operations (read, write, erase, verify).
    /// </summary>
    internal sealed class DfuMemoryOperations
    {
        private readonly DfuProtocolHandler protocol;
        private readonly FunctionalDescriptor dfuDescriptor;

        internal DfuMemoryOperations(
            DfuProtocolHandler protocol,
            FunctionalDescriptor dfuDescriptor)
        {
            this.protocol = protocol ?? throw new ArgumentNullException(nameof(protocol));
            this.dfuDescriptor = dfuDescriptor;
        }

        /// <summary>
        /// Fires on operation progress change.
        /// </summary>
        internal event EventHandler<DfuProgressEventArgs> ProgressChanged;

        /// <summary>
        /// Reads data from memory.
        /// </summary>
        internal byte[] Read(uint startAddress, int numBytes)
        {
            if (numBytes < 0)
                throw new ArgumentOutOfRangeException(nameof(numBytes), "Number of bytes to read cannot be negative.");

            if (numBytes == 0)
            {
                ReportProgress(1, 1, "No data to read", "Reading");
                return Array.Empty<byte>();
            }

            ulong maxLen = (ulong)uint.MaxValue - startAddress + 1UL;
            if ((ulong)numBytes > maxLen)
                throw new ArgumentOutOfRangeException(nameof(numBytes), "Read range exceeds 32-bit address space.");

            int transferSize = dfuDescriptor.TransferSize;
            if (transferSize <= 0)
                throw new DfuException("Invalid DFU transfer size reported by device.");

            try
            {
                protocol.ResetToIdle();

                ReportProgress(0, 1, $"Setting address pointer to: 0x{startAddress:X8}", "Reading");
                protocol.SetAddressPointer(startAddress);

                // Many devices need an abort to transition cleanly before uploads start.
                protocol.Abort();

                // 0 and 1 are reserved
                ushort blockNr = DfuConstants.FirstDataBlockNumber;
                int offset = 0;

                ReportProgress(0, numBytes, $"0 of {numBytes} bytes read", "Reading", "Bytes");

                byte[] result = new byte[numBytes];

                while (offset < numBytes)
                {
                    int transferLen = Math.Min(transferSize, numBytes - offset);

                    // never request less than minimum read length, but only copy what we need.
                    // This call allocates a new buffer each time, worst for FW update case ~20 buffers. Tolerable.
                    byte[] chunk = protocol.Upload(blockNr, Math.Max(transferLen, DfuConstants.MinimumReadLength))
                        ?? Array.Empty<byte>();

                    if (chunk.Length < transferLen)
                        throw new DfuException($"Short read from device: " +
                            $"requested {transferLen} bytes, received {chunk.Length} bytes.");

                    Buffer.BlockCopy(chunk, 0, result, offset, Math.Min(chunk.Length, transferLen));

                    offset += transferLen;
                    ReportProgress(offset, numBytes, $"{offset} of {numBytes} bytes read", "Reading", "Bytes");

                    blockNr++;

                    if (blockNr == 0)
                    {
                        // Return to idle, rebase address pointer, restart block numbering from 2.
                        protocol.Abort();

                        // Won't overflow because of earlier checks.
                        uint address = (uint)(startAddress + (ulong)offset);
                        ReportProgress(0, 1, $"Setting address pointer to: 0x{address:X8}", "Reading");
                        protocol.SetAddressPointer(address);

                        blockNr = DfuConstants.FirstDataBlockNumber;
                    }
                }

                ReportProgress(numBytes, numBytes, $"Read {numBytes} bytes successfully", "Reading", "Bytes");

                return result;
            }
            finally
            {
                try { protocol.Abort(); } catch { /* best-effort */ }
            }
        }

        /// <summary>
        /// Writes data to memory (flash memory must be erased first).
        /// Target memory range should be contiguous.
        /// </summary>
        internal void Write(byte[] data, uint startAddress)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            if (data.Length == 0)
            {
                ReportProgress(1, 1, "No data to write", "Writing");
                return;
            }

            ulong maxLen = (ulong)uint.MaxValue - startAddress + 1UL;
            if ((ulong)data.Length > maxLen)
                throw new ArgumentOutOfRangeException(nameof(data), "Write range exceeds 32-bit address space.");

            int transferSize = dfuDescriptor.TransferSize;

            if (transferSize <= 0)
                throw new DfuException("Invalid DFU transfer size reported by device.");

            try
            {
                // Best-effort: ensure we are not in an error state and return to idle if abortable.
                protocol.ResetToIdle();

                ReportProgress(0, 1, $"Setting address pointer to: 0x{startAddress:X8}", "Writing");
                protocol.SetAddressPointer(startAddress);

                // 0 and 1 are reserved in DFUse
                ushort blockNr = DfuConstants.FirstDataBlockNumber;
                int offset = 0;

                ReportProgress(0, data.Length, $"0 of {data.Length} bytes written", "Writing", "Bytes");

                // allocate once and reuse
                byte[] chunk = new byte[transferSize];

                while (offset < data.Length)
                {
                    int transferLen = Math.Min(transferSize, data.Length - offset);

                    // Need exact-length buffer because ControlTransfer uses array.Length as transfer length.
                    if (chunk.Length != transferLen)
                        Array.Resize(ref chunk, transferLen);

                    Buffer.BlockCopy(data, offset, chunk, 0, transferLen);

                    protocol.Dnload(blockNr, chunk);

                    offset += transferLen;

                    ReportProgress(offset, data.Length, $"{offset} of {data.Length} bytes written", "Writing", "Bytes");

                    blockNr++;

                    // Handle block number wraparound: 65535 -> 0
                    if (blockNr == 0)
                    {
                        // Return to idle.
                        protocol.Abort();

                        // Rebase the address pointer so subsequent blocks map correctly.
                        // Won't overflow because of earlier checks.
                        uint address = (uint)(startAddress + (ulong)offset);
                        ReportProgress(0, 1, $"Setting address pointer to: 0x{address:X8}", "Writing");
                        protocol.SetAddressPointer(address);

                        blockNr = DfuConstants.FirstDataBlockNumber;
                    }
                }

                ReportProgress(1, 1, $"Wrote {data.Length} bytes successfully", "Writing", "Bytes");
            }
            finally
            {
                try { protocol.Abort(); } catch { /* best-effort */ }
            }
        }

        /// <summary>
        /// Erases flash memory. Only flash is erasable, this call requires memory layout.
        /// Complete or selective erase supported. Mass erase preferred when possible.
        /// </summary>
        internal void EraseFlash(MemoryLayout memoryLayout, bool preferMassErase = true,
            uint startAddress = 0, uint endAddress = 0, int? timeoutMs = null)
        {
            if (memoryLayout == null)
                throw new ArgumentNullException(nameof(memoryLayout));

            ReportProgress(0, 1, $"Flash Memory layout:\r\n{memoryLayout}", "Erasing");

            try
            {
                protocol.ResetToIdle();

                if (preferMassErase || (memoryLayout.IsFallbackLayout))
                {
                    ReportProgress(0, null, "Erasing entire flash memory", "Erasing");
                    protocol.Erase(true, timeoutMs: timeoutMs);
                    protocol.Abort();
                    ReportProgress(1, 1, "Erased entire flash memory", "Erasing");
                    return;
                }

                // If no addresses specified, erase entire memory block by block.
                // Avoids possible mass erase timeouts on large memory sizes.
                if (startAddress == 0 && endAddress == 0)
                {
                    startAddress = memoryLayout.StartAddress;
                    endAddress = memoryLayout.EndAddress;
                }

                if (endAddress < startAddress)
                    throw new ArgumentException($"{nameof(endAddress)} must be >= {nameof(startAddress)}.");

                memoryLayout.ValidateAddressRange(startAddress, endAddress);

                int firstBlockIdx = memoryLayout.FindBlockIndex(startAddress);
                int lastBlockIdx = memoryLayout.FindBlockIndex(endAddress);

                var (alignedStart, alignedEnd) = memoryLayout.GetBlockAlignedRange(startAddress, endAddress);

                // Warn if addresses are not block-aligned (may erase more than expected)
                if (startAddress != alignedStart || endAddress != alignedEnd)
                {
                    ReportProgress(0, 1,
                        $"Warning: Addresses adjusted to block boundaries. " +
                        $"Erasing [0x{alignedStart:X8}..0x{alignedEnd:X8}]", "Erasing");
                }

                //lastBlock = 15; // DEBUGGING

                // Validate all blocks are erasable
                for (int i = firstBlockIdx; i <= lastBlockIdx; i++)
                {
                    var block = memoryLayout.Blocks[i];

                    if (!block.Permissions.IsErasable())
                        throw new DfuException($"Cannot erase non-erasable memory block " +
                            $"{i} @ 0x{block.StartAddress:X8}. Try Mass Erase.");
                }

                int totalBlocks = lastBlockIdx - firstBlockIdx + 1;

                for (int i = firstBlockIdx; i <= lastBlockIdx; i++)
                {
                    var block = memoryLayout.Blocks[i];

                    ReportProgress(i - firstBlockIdx, totalBlocks, $"Erasing flash memory block {i} @ 0x{block.StartAddress:X8}", "Erasing", "Blocks");

                    protocol.Erase(false, block.StartAddress);

                    ReportProgress(i - firstBlockIdx + 1, totalBlocks, $"Erased flash memory block {i} @ 0x{block.StartAddress:X8}", "Erasing", "Blocks");
                }

                ReportProgress(1, 1, "Selective flash erase completed", "Erasing");
            }
            finally
            {
                try { protocol.Abort(); } catch { /* best-effort */ }
            }
        }

        /// <summary>
        /// Verifies contiguous memory contents against expected data.
        /// </summary>
        internal void Verify(byte[] expectedData, uint startAddress)
        {
            if (expectedData == null)
                throw new ArgumentNullException(nameof(expectedData));

            if (expectedData.Length == 0)
                return;

            ReportProgress(0, 1, "Verifying FW Image...", "Verifying");

            byte[] readBack = Read(startAddress, expectedData.Length);

            if (readBack.Length != expectedData.Length)
                throw new DfuVerificationException("Image verification failed: length mismatch.");

            for (int i = 0; i < expectedData.Length; i++)
            {
                if (expectedData[i] != readBack[i])
                {
                    ulong mismatchAddr64 = startAddress + (ulong)i;
                    uint? mismatchAddr = mismatchAddr64 <= uint.MaxValue ? (uint)mismatchAddr64 : (uint?)null;
                    throw new DfuVerificationException(
                        $"Image verification failed at offset {i}.",
                        i,
                        mismatchAddr);
                }
            }

            ReportProgress(1, 1, "FW Image verified: True", "Verifying");
        }

        /// <summary>
        /// Removes read protection from memory.
        /// </summary>
        internal void ReadUnprotect()
        {
            ReportProgress(0, null, "Unprotecting memory", "Unprotecting");
            try
            {
                protocol.ReadUnprotect();
                ReportProgress(0, 0, "Flash memory unprotected", "Unprotecting");
            }
            finally
            {
                try { protocol.Abort(); } catch { /* best-effort */ }
            }
        }

        private void ReportProgress(int doneSoFar, int? total, string message, string stage = "", string units = "")
        {
            ProgressChanged?.Invoke(this, new DfuProgressEventArgs(doneSoFar, total, message, stage, units));
        }
    }
}

