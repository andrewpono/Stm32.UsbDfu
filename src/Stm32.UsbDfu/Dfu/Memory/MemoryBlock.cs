using System;


namespace Anp.Stm32.UsbDfu.Dfu.Memory
{
    /// <summary>
    /// Represents a flash memory unit that can be read/written/erased (depending on permissions) as a whole.
    /// </summary>
    public readonly struct MemoryBlock : IEquatable<MemoryBlock>, IComparable<MemoryBlock>
    {
        /// <summary>
        /// Represents the starting address of the memory block or resource.
        /// </summary>
        public uint StartAddress { get; }

        /// <summary>
        /// Gets the size, in bytes, represented by this instance.
        /// </summary>
        public uint Size { get; }

        /// <summary>
        /// Gets the set of permissions associated with the memory block.
        /// </summary>
        public MemoryPermissions Permissions { get; }

        internal MemoryBlock(uint startAddress, uint size, MemoryPermissions permissions)
        {
            StartAddress = startAddress;
            Size = size;
            Permissions = permissions;
        }

        internal bool OverlapsInAddressSpace(MemoryBlock other)
        {
            // structs can't be null
            if (Size == 0 || other.Size == 0)
                return false;

            // Prevent math overflows
            ulong s1 = StartAddress;
            ulong e1 = s1 + Size - 1UL;

            ulong s2 = other.StartAddress;
            ulong e2 = s2 + other.Size - 1UL;

            // Optional: if > uint.MaxValue invalid, throw here.
            return s1 <= e2 && s2 <= e1;
        }

        /// <summary>
        /// Determines whether the current MemoryBlock instance is equal to the specified MemoryBlock based on start
        /// address, size, and permissions.
        /// </summary>
        /// <param name="other">The MemoryBlock to compare with the current instance.</param>
        /// <returns>true if the specified MemoryBlock has the same start address, size, and permissions as the current instance;
        /// otherwise, false.</returns>
        public bool Equals(MemoryBlock other)
        {
            return StartAddress == other.StartAddress && Size == other.Size && Permissions == other.Permissions;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            if (obj is MemoryBlock block)
                return Equals(block);
            // type mismatch
            return false;
        }

        /// <summary>
        /// Determines whether two MemoryBlock instances are equal.
        /// </summary>
        /// <param name="a">The first MemoryBlock to compare.</param>
        /// <param name="b">The second MemoryBlock to compare.</param>
        /// <returns>true if the specified MemoryBlock instances are equal; otherwise, false.</returns>
        public static bool operator == (MemoryBlock a, MemoryBlock b)
        {
            return a.Equals(b);
        }

        /// <summary>
        /// Determines whether two MemoryBlock instances are not equal.
        /// </summary>
        /// <param name="a">The first MemoryBlock to compare.</param>
        /// <param name="b">The second MemoryBlock to compare.</param>
        /// <returns>true if the specified MemoryBlock instances are not equal; otherwise, false.</returns>
        public static bool operator != (MemoryBlock a, MemoryBlock b)
        {
            return !(a == b);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return StartAddress.GetHashCode() ^ Size.GetHashCode() ^ Permissions.GetHashCode();
        }

        /// <summary>
        /// Compares the current MemoryBlock instance with another MemoryBlock based on their start addresses.
        /// </summary>
        /// <param name="other">The MemoryBlock to compare with the current instance.</param>
        /// <returns>A value less than zero if the current instance precedes <paramref name="other"/>; zero if they have the same
        /// start address; or a value greater than zero if the current instance follows <paramref name="other"/>.</returns>
        public int CompareTo(MemoryBlock other)
        {
            return StartAddress.CompareTo(other.StartAddress);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return $"[0x{StartAddress:X8} - 0x{(StartAddress + Size - 1):X8}] ({Size} bytes, {Permissions})";
        }
    }
}

