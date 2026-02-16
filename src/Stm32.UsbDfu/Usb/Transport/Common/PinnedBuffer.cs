using System;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Transport.Common
{
    /// <summary>
    /// Provides a disposable wrapper for pinning managed objects in memory for unmanaged interop.
    /// Supports byte arrays and null values.
    /// </summary>
    internal sealed class PinnedBuffer : IDisposable
    {
        private GCHandle handle;
        private bool disposed;

        /// <summary>
        /// Gets the address of the pinned object, or IntPtr.Zero if the buffer is null/empty.
        /// </summary>
        internal IntPtr Address { get; private set; }

        /// <summary>
        /// Gets the length of the pinned buffer in bytes, or 0 if the buffer is null/empty.
        /// </summary>
        internal int Length { get; private set; }

        /// <summary>
        /// Initializes a new instance with a byte array.
        /// </summary>
        /// <param name="buffer">The byte array to pin, or null.</param>
        internal PinnedBuffer(byte[] buffer)
        {
            if (buffer != null && buffer.Length > 0)
            {
                handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                Address = handle.AddrOfPinnedObject();
                Length = buffer.Length;
            }
            else
            {
                handle = default;
                Address = IntPtr.Zero;
                Length = 0;
            }
        }

        /// <summary>
        /// Private constructor for factory methods.
        /// </summary>
        private PinnedBuffer()
        {
            Address = IntPtr.Zero;
            Length = 0;
            handle = default;
        }

        /// <summary>
        /// Creates a pinned buffer that is empty (null-equivalent for interop).
        /// </summary>
        /// <returns>A PinnedBuffer with IntPtr.Zero address and 0 length.</returns>
        internal static PinnedBuffer Empty()
        {
            return new PinnedBuffer(null);
        }

        /// <summary>
        /// Releases the pinned memory handle.
        /// </summary>
        public void Dispose()
        {
            if (disposed)
                return;

            if (handle.IsAllocated)
                handle.Free();

            // defensive and explicit
            handle = default;

            disposed = true;

            GC.SuppressFinalize(this);
        }

        ~PinnedBuffer()
        {
            Dispose();
        }

        /// <summary>
        /// Gets a value indicating whether this buffer represents a null/empty buffer.
        /// </summary>
        internal bool IsEmpty => Address == IntPtr.Zero;
    }
}

