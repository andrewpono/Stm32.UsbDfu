using System;


namespace Anp.Stm32.UsbDfu.Dfu.Memory
{
    /// <summary>
    /// Defines the set of permissions for a memory block in DFU mode.
    /// </summary>
    /// <remarks>DFUse memory permission flags decoded from the trailing letter in the
    /// interface string (a..g). The value is derived from permChar.</remarks>
    [Flags]
    public enum MemoryPermissions
    {
        /// <summary>Indicates that the memory region is not accessible for any operations.</summary>
        Inaccessible = 0,
        
        /// <summary>Indicates that the memory region can be read.</summary>
        Readable = 1,
        
        /// <summary>Indicates that the memory region can be erased.</summary>
        Erasable = 2,
        
        /// <summary>Indicates that the memory region can be written to.</summary>
        Writable = 4,
    }
}

