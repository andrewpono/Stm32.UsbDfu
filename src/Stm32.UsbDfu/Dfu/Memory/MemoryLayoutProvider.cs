using System.Diagnostics;


namespace Anp.Stm32.UsbDfu.Dfu.Memory
{
    /// <summary>
    /// Provides a fallback memory layout when device-specific layout cannot be parsed.
    /// This layout covers the entire STM32 address space and forces mass erase operations
    /// to avoid corrupting memory with incorrect block boundaries.
    /// </summary>
    internal static class MemoryLayoutProvider
    {
        // Cached immutable instance.
        private static MemoryLayout cachedLayout;
        private static readonly object lockObj = new object();

        /// <summary>
        /// Gets the default fallback memory layout.
        /// Uses the entire addressable STM32 flash space (0x08000000 to 0xFFFFFFFF).
        /// </summary>
        /// <remarks>
        /// The oversized block is intentional - it ensures compatibility with any STM32 device
        /// and forces mass erase operations (selective erase is unsafe without knowing actual layout).
        /// </remarks>
        internal static MemoryLayout CreateFallbackFlashLayout()
        {
            if (cachedLayout != null)
                return cachedLayout;

            lock (lockObj)
            {
                if (cachedLayout != null)
                    return cachedLayout;

                var layout = new MemoryLayout("FallbackFlash", isFallbackLayout: true);

                // Cover entire addressable flash space.
                // Off-by-one note:
                //   The range is inclusive, so the size must include the last address 0xFFFFFFFF:
                //     size = (uint.MaxValue - startAddress) + 1
                ulong size64 = (ulong)uint.MaxValue - DfuConstants.DefaultFlashStartAddress + 1UL;
                uint size = checked((uint)size64);
                layout.AppendBlock(new MemoryBlock(
                    startAddress: DfuConstants.DefaultFlashStartAddress,
                    size: size,
                    permissions: MemoryPermissions.Readable |
                                MemoryPermissions.Erasable |
                                MemoryPermissions.Writable));

                layout.Freeze();

                cachedLayout = layout;
                return cachedLayout;
            }
        }

        /// <summary>
        /// Resets the cached layout. Used for testing purposes only.
        /// </summary>
        [Conditional("DEBUG")]
        internal static void ResetCache()
        {
            lock (lockObj)
            {
                cachedLayout = null;
            }
        }
    }
}
