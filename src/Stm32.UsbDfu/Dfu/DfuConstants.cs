namespace Anp.Stm32.UsbDfu.Dfu
{
    internal static class DfuConstants
    {
        /// <summary>
        /// Standard STM32 internal flash start address.
        /// </summary>
        internal const uint DefaultFlashStartAddress = 0x08000000;

        /// <summary>
        /// Reserved block numbers 0 and 1 are used for DFUse special commands.
        /// Normal data transfers start at block 2.
        /// </summary>
        internal const ushort FirstDataBlockNumber = 2;

        /// <summary>
        /// Timeout for status polling and error recovery, in milliseconds.
        /// Not configurable - if recovery takes this long, device is unresponsive.
        /// </summary>
        internal const int StatusPollTimeoutMs = 5000;

        /// <summary>
        /// Maximum allowed timeout for memory operations, in milliseconds.
        /// Long running operations (e.g., mass erase) may require extended time.
        /// Based on observed STM32F427 mass erase times (~15s for 2MB flash).
        /// </summary>
        internal const int MaximumOperationTimeoutMs = 40000;

        /// <summary>
        /// Minimum polling interval in milliseconds. Arbitrary.
        /// Even if device returns bwPollTimeout=0, enforce this minimum to prevent
        /// excessive USB bus traffic and CPU usage.
        /// </summary>
        internal const int MinimumPollIntervalMs = 50;

        /// <summary>
        /// Minimum allowed length for read operations, in bytes.
        /// 2 per DFU specification.
        /// </summary>
        internal const int MinimumReadLength = 2;

        /// <summary>
        /// DFU device default interface index, usually just one interface exposed.
        /// </summary>
        internal const int DefaultInterfaceNumber = 0;
    }
}

