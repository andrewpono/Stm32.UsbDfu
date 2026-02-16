

namespace Anp.Stm32.UsbDfu.Dfu.Memory
{
    /// <summary>
    /// MemoryPermissions extension methods.
    /// </summary>
    public static class MemoryPermissionsExtensions
    {

        /// <summary>
        /// Gets whether the memory permissions includes Readable.
        /// </summary>
        /// <param name="perm">Memory permissions</param>
        /// <returns>True if readable, false otherwise</returns>
        public static bool IsReadable(this MemoryPermissions perm)
        {
            return (perm & MemoryPermissions.Readable) != 0;
        }

        /// <summary>
        /// Gets whether the memory permissions includes Erasable.
        /// </summary>
        /// <param name="perm">Memory permissions</param>
        /// <returns>True if erasable, false otherwise</returns>
        public static bool IsErasable(this MemoryPermissions perm)
        {
            return (perm & MemoryPermissions.Erasable) != 0;
        }

        /// <summary>
        /// Gets whether the memory permissions includes Writable.
        /// </summary>
        /// <param name="perm">Memory permissions</param>
        /// <returns>True if writable, false otherwise</returns>
        public static bool IsWritable(this MemoryPermissions perm)
        {
            return (perm & MemoryPermissions.Writable) != 0;
        }
    }
}

